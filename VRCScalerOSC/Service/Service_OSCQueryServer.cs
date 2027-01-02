using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace VRCScalerOSC.Service
{
    /// <summary>
    /// The HTTP server of OSCQuery. VRChat and other applications read from it which OSC addresses this application
    /// wants to receive, and on which port.
    /// </summary>
    /// <remarks>
    /// The answers are the same as those of the VRChat.OSCQuery library, which was used before: a query for a single
    /// attribute, for example ?VALUE, returns the whole node. Only HOST_INFO has an answer of its own.
    /// </remarks>
    public sealed class Service_OSCQueryServer : IDisposable
    {
        /// <summary>What other applications may do with an address (ACCESS in OSCQuery).</summary>
        public enum Access
        {
            None = 0,
            ReadOnly = 1,
            WriteOnly = 2,
            ReadWrite = 3
        }

        private const int MaxRequestLength = 16 * 1024;
        private static readonly TimeSpan _requestTimeout = TimeSpan.FromSeconds(5);
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly Lock _lock = new();
        private readonly JsonObject _root = new()
        {
            ["DESCRIPTION"] = "root node",
            ["FULL_PATH"] = "/",
            ["ACCESS"] = (int)Access.None,
            ["CONTENTS"] = new JsonObject()
        };

        public string Name { get; }
        public IPAddress HostIP { get; }
        public int TcpPort { get; }
        public IPAddress OscIP { get; }
        public int OscPort { get; }

        /// <summary>Opens a free TCP port. Requests are answered after <see cref="Start"/>.</summary>
        public Service_OSCQueryServer(string name, IPAddress hostIP, IPAddress oscIP, int oscPort)
        {
            Name = name;
            HostIP = hostIP;
            OscIP = oscIP;
            OscPort = oscPort;
            _listener = new TcpListener(hostIP, 0);
            _listener.Start();
            TcpPort = ((IPEndPoint)_listener.LocalEndpoint).Port;
        }

        /// <summary>Begins to answer requests. Call once, after the addresses have been added.</summary>
        public void Start()
        {
            _ = Task.Run(AcceptAsync);
        }

        /// <summary>Closes the port.</summary>
        public void Dispose()
        {
            _cts.Cancel();
            _listener.Stop();
        }

        /// <summary>Adds an address this application wants to receive. Returns false if it was added before: an address has one type only.</summary>
        /// <param name="type">The OSC type tags, for example "f" or "ffffff".</param>
        public bool AddEndpoint(string path, string type, Access access, params JsonNode[] values)
        {
            string[] names = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (names.Length == 0)
            {
                return false;
            }
            lock (_lock)
            {
                JsonObject contents = _root["CONTENTS"]!.AsObject();
                string currentPath = "";
                foreach (string name in names.SkipLast(1))
                {
                    currentPath += "/" + name;
                    if (contents[name] is not JsonObject node)
                    {
                        node = new JsonObject { ["FULL_PATH"] = currentPath, ["ACCESS"] = (int)Access.None };
                        contents[name] = node;
                    }
                    if (node["CONTENTS"] is not JsonObject children)
                    {
                        children = [];
                        node["CONTENTS"] = children;
                    }
                    contents = children;
                }
                if (contents.ContainsKey(names[^1]))
                {
                    return false;
                }
                JsonObject endpoint = new()
                {
                    ["DESCRIPTION"] = "",
                    ["FULL_PATH"] = path,
                    ["ACCESS"] = (int)access,
                    ["TYPE"] = type
                };
                if (values.Length > 0)
                {
                    endpoint["VALUE"] = new JsonArray(values);
                }
                contents[names[^1]] = endpoint;
                return true;
            }
        }

        private async Task AcceptAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync(_cts.Token);
                    _ = AnswerAsync(client);
                }
                catch (Exception) when (_cts.IsCancellationRequested)
                {
                    return;
                }
                catch (SocketException ex)
                {
                    // For example a connection closed before it was accepted. The pause avoids a busy loop if it stays.
                    Debug.WriteLine($"OSCQuery accept error: {ex.Message}");
                    await Task.Delay(100);
                }
            }
        }

        private async Task AnswerAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                    timeout.CancelAfter(_requestTimeout);
                    NetworkStream stream = client.GetStream();
                    string? requestLine = await ReadRequestLineAsync(stream, timeout.Token);
                    if (requestLine == null)
                    {
                        return;
                    }
                    (string status, string contentType, string body) = GetAnswer(requestLine);
                    byte[] content = Encoding.UTF8.GetBytes(body);
                    string header = $"HTTP/1.1 {status}\r\n" +
                        $"Content-Type: {contentType}\r\n" +
                        $"Content-Length: {content.Length}\r\n" +
                        "Cache-Control: no-cache\r\n" +
                        "Pragma: no-cache\r\n" +
                        "Connection: close\r\n\r\n";
                    await stream.WriteAsync((byte[])[.. Encoding.ASCII.GetBytes(header), .. content], timeout.Token);
                    client.Client.Shutdown(SocketShutdown.Send);
                }
                catch (Exception ex)
                {
                    // The other application has gone or is too slow. It must not end the server.
                    Debug.WriteLine($"OSCQuery answer error: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Returns the first line of the request, or null if it is not complete. Reads the whole header, because closing
        /// a connection with unread data resets it and the answer may be lost.
        /// </summary>
        private static async Task<string?> ReadRequestLineAsync(NetworkStream stream, CancellationToken cancel)
        {
            byte[] buffer = new byte[MaxRequestLength];
            int length = 0;
            while (length < buffer.Length)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(length), cancel);
                if (read == 0)
                {
                    return null;
                }
                length += read;
                if (buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8) >= 0)
                {
                    return Encoding.ASCII.GetString(buffer, 0, buffer.AsSpan(0, length).IndexOf("\r\n"u8));
                }
            }
            return null;
        }

        private (string Status, string ContentType, string Body) GetAnswer(string requestLine)
        {
            const string Text = "text/plain; charset=utf-8";
            const string Json = "application/json";
            string[] parts = requestLine.Split(' ');
            if (parts.Length != 3)
            {
                return ("400 Bad Request", Text, "Bad request");
            }
            if (parts[0] != "GET")
            {
                return ("405 Method Not Allowed", Text, "Only GET is supported");
            }
            string[] target = parts[1].Split('?', 2);
            if (target.Length > 1 && target[1].Split('&', '=')[0] == "HOST_INFO")
            {
                return ("200 OK", Json, GetHostInfo().ToJsonString());
            }
            lock (_lock)
            {
                JsonNode? node = _root;
                foreach (string name in Uri.UnescapeDataString(target[0]).Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    node = node?["CONTENTS"]?[name];
                }
                return node == null ? ("404 Not Found", Text, "OSC Path not found") : ("200 OK", Json, node.ToJsonString());
            }
        }

        private JsonObject GetHostInfo() => new()
        {
            ["NAME"] = Name,
            ["EXTENSIONS"] = new JsonObject
            {
                ["ACCESS"] = true,
                ["CLIPMODE"] = false,
                ["RANGE"] = true,
                ["TYPE"] = true,
                ["VALUE"] = true
            },
            ["OSC_IP"] = OscIP.ToString(),
            ["OSC_PORT"] = OscPort,
            ["OSC_TRANSPORT"] = "UDP"
        };
    }
}
