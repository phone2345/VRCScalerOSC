using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using VRC.OSCQuery;
using VRCScalerOSC.Model;

namespace VRCScalerOSC.Service
{

    public class Service_VRCOSCQuery : IDisposable
    {
        private OSCQueryService? _service;
        private Service_OSCDiscovery? _discovery;
        private readonly System.Threading.Timer _networkChangedTimer;
        private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(5) };
        public int? TcpPort { get { return _service?.TcpPort; } }
        public int? OscPort { get { return _service?.OscPort; } }
        public string? HostIP { get { return _service?.HostIP.ToString(); } }
        public string? OscIP { get { return _service?.OscIP.ToString(); } }
        public Dictionary<string, OSCQueryServiceProfile> ProfileList = [];
        public List<string> IgnoreProfileList = [];
        public string? CurrentAvatarId = "";
        public delegate void EventHandler(OSCQueryServiceProfile? profile, List<OSCData> data);
        public event EventHandler? VRCDatareceived;

        public Service_VRCOSCQuery()
        {
            _networkChangedTimer = new System.Threading.Timer(_ => RefreshNetwork(), null, Timeout.Infinite, Timeout.Infinite);
        }

        public void Dispose()
        {
            Stop();
            _networkChangedTimer.Dispose();
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Stops the previous service and advertises a new one. UdpPort should already be bound, so that other
        /// applications are never told to send to a port nobody listens on.
        /// </summary>
        public int ReStart(IPAddress LocalIp, int UdpPort = 9001)
        {
            using InvariantCulture _ = new();
            Stop();
            IgnoreProfileList.Clear();
            lock (ProfileList)
            {
                ProfileList.Clear();
            }
            // Other applications may remember a service by its name only, so a new port needs a new name.
            string serviceName = $"VRCScalerOSC-{Random.Shared.Next(0x10000):X4}";
            Service_OSCDiscovery discovery = new();
            _discovery = discovery;
            try
            {
                _service = new OSCQueryServiceBuilder()
                    .WithServiceName(serviceName)
                    .WithUdpPort(UdpPort <= 0 ? FindPortInRange(9010, 9100) : UdpPort)
                    .WithTcpPort(GetAvailablePort())
                    .WithHostIP(LocalIp)
                    .WithOscIP(LocalIp)
                    .AddListenerForServiceType(Service_OnOscQueryServiceAdded, OSCQueryServiceProfile.ServiceType.OSCQuery)
                    .WithDiscovery(discovery)
                    .StartHttpServer()
                    .Build();
                AddEndPoint();
                _service.AdvertiseOSCQueryService(serviceName, _service.TcpPort);
                _service.AdvertiseOSCService(serviceName, _service.OscPort);
                discovery.Start();
                // The library follows network changes on Windows, the Android app reports them itself.
                if (!OperatingSystem.IsWindows() && !OperatingSystem.IsAndroid())
                {
                    NetworkChange.NetworkAddressChanged += NetworkChange_NetworkAddressChanged;
                }
                return _service.OscPort;
            }
            catch
            {
                Stop();
                throw;
            }
        }

        /// <summary>
        /// Whether a VRChat found on this device still has its OSCQuery service open. It closes together with VRChat.
        /// </summary>
        public bool IsVRChatRunning()
        {
            OSCQueryServiceProfile[] profiles;
            lock (ProfileList)
            {
                profiles = [.. ProfileList.Values];
            }
            return profiles.Any(profile => IsLocalAddress(profile.address) && IsPortOpen(profile.address, profile.port));
        }

        public static bool IsLocalAddress(IPAddress address)
        {
            if (IPAddress.IsLoopback(address))
            {
                return true;
            }
            try
            {
                using Socket socket = new(address.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
                socket.Bind(new IPEndPoint(address, 0));
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        private static bool IsPortOpen(IPAddress address, int port)
        {
            using Socket socket = new(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            using CancellationTokenSource timeout = new(2000);
            try
            {
                socket.ConnectAsync(new IPEndPoint(address, port), timeout.Token).AsTask().GetAwaiter().GetResult();
                return true;
            }
            catch (OperationCanceledException)
            {
                // Nobody refused the connection: VRChat is only suspended, for example while the headset sleeps.
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        /// <summary>Makes the running service visible again after a network change, without restarting it.</summary>
        public void RefreshNetwork()
        {
            using InvariantCulture _ = new();
            IgnoreProfileList.Clear();
            _discovery?.Start();
        }

        private void NetworkChange_NetworkAddressChanged(object? sender, EventArgs e)
        {
            // One change raises several events: wait until the addresses have settled.
            _networkChangedTimer.Change(1000, Timeout.Infinite);
        }

        private void Service_OnOscQueryServiceAdded(OSCQueryServiceProfile obj)
        {
            if (obj.name.Contains("VRChat-Client"))
            {
                lock (ProfileList)
                {
                    ProfileList[obj.name] = obj;
                }
            }
            if (VRCDatareceived != null && obj.name.Contains("VRChat-Client") && GetVRCInitOSCData(obj, out List<OSCData> oOSCDataList))
            {
                string AvatarId = oOSCDataList.Find((data) => { return data.Addr == "/avatar/change"; })?.ValueString ?? "";
                if (oOSCDataList.Count > 0)
                {
                    CurrentAvatarId = AvatarId;
                    if (oOSCDataList.Count > 0)
                    {
                        VRCDatareceived.Invoke(obj, oOSCDataList);
                    }
                }
            }
        }
        public void Stop()
        {
            using InvariantCulture _ = new();
            NetworkChange.NetworkAddressChanged -= NetworkChange_NetworkAddressChanged;
            _networkChangedTimer.Change(Timeout.Infinite, Timeout.Infinite);
            // Say goodbye while the HTTP server is still running, then close it.
            _discovery?.Dispose();
            _discovery = null;
            _service?.Dispose();
            _service = null;
        }

        /// <summary>
        /// The OSCQuery libraries search text with the rules of the system language. Thai ignores the "/" of a path,
        /// which ends in an endless recursion and closes the application. The threads and timers started meanwhile keep this culture.
        /// </summary>
        private sealed class InvariantCulture : IDisposable
        {
            private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
            public InvariantCulture() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            public void Dispose() => CultureInfo.CurrentCulture = _culture;
        }

        private void AddEndPoint()
        {
            _service?.AddEndpoint<string>("/avatar/change", Attributes.AccessValues.WriteOnly);
            _service?.AddEndpoint<int>("/avatar/parameters/*", Attributes.AccessValues.ReadWrite);
            _service?.AddEndpoint<bool>("/avatar/parameters/*", Attributes.AccessValues.ReadWrite);
            _service?.AddEndpoint<float>("/avatar/parameters/*", Attributes.AccessValues.ReadWrite);
            _service?.AddEndpoint<bool>("/avatar/eyeheightscalingallowed", Attributes.AccessValues.WriteOnly);
            _service?.AddEndpoint("/tracking/vrsystem/head/pose", "ffffff", Attributes.AccessValues.WriteOnly);
            _service?.AddEndpoint("/tracking/vrsystem/leftwrist/pose", "ffffff", Attributes.AccessValues.WriteOnly);
            _service?.AddEndpoint("/tracking/vrsystem/rightwrist/pose", "ffffff", Attributes.AccessValues.WriteOnly);
            _service?.AddEndpoint<bool>("/CtrlInput/LeftTriggerClick", Attributes.AccessValues.ReadWrite, [false]);
            _service?.AddEndpoint<bool>("/CtrlInput/LeftGripClick", Attributes.AccessValues.ReadWrite, [false]);
            _service?.AddEndpoint<bool>("/CtrlInput/RightTriggerClick", Attributes.AccessValues.ReadWrite, [false]);
            _service?.AddEndpoint<bool>("/CtrlInput/RightGripClick", Attributes.AccessValues.ReadWrite, [false]);
            _service?.AddEndpoint<int>("/usercamera/*", Attributes.AccessValues.ReadWrite);
            _service?.AddEndpoint<bool>("/usercamera/*", Attributes.AccessValues.ReadWrite);
            _service?.AddEndpoint<float>("/usercamera/*", Attributes.AccessValues.ReadWrite);
            _service?.AddEndpoint("/usercamera/Pose", "ffffff", Attributes.AccessValues.WriteOnly);
        }
        static int GetAvailablePort()
        {
            TcpListener l = new(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }
        /// <summary>Returns a random free UDP port in the range.</summary>
        public static int FindPortInRange(int startPort, int endPort)
        {
            Random random = new();
            List<int> portList = [];
            for (int port = startPort; port <= endPort; port++)
            {
                portList.Add(port);
            }
            for (int i = 0; i < (endPort - startPort) * 10; i++)
            {
                int a = random.Next(portList.Count);
                int b = random.Next(portList.Count);
                (portList[b], portList[a]) = (portList[a], portList[b]);
            }
            foreach (int port in portList)
            {
                try
                {
                    using UdpClient udp = new(AddressFamily.InterNetwork) { ExclusiveAddressUse = true };
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, port));
                    return port;
                }
                catch (SocketException)
                {
                    continue;
                }
            }
            return Extensions.GetAvailableUdpPort();
        }

        public bool GetVRCInitOSCData(OSCQueryServiceProfile profile, out List<OSCData> returnOSCDataList)
        {
            returnOSCDataList = [];
            if (IgnoreProfileList.Contains(profile.name))
            {
                return false;
            }
            try
            {
                string url = $"http://{profile.address}:{profile.port}/";
                string jsonResponse = _httpClient.GetStringAsync(url).Result;
                if (jsonResponse != null)
                {
                    returnOSCDataList = ParseOscTree(jsonResponse);
                }
                return true;
            }
            catch (AggregateException ex)
            {
                if (ex.InnerException is HttpRequestException)
                {
                    IgnoreProfileList.Add(profile.name);
                }
                Debug.WriteLine(ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                return false;
            }
        }
        public static List<OSCData> ParseOscTree(string jsonResponse)
        {
            var resultList = new List<OSCData>();
            var root = JsonNode.Parse(jsonResponse);
            TraverseNode(root, "", resultList);
            return resultList;
        }
        private static void TraverseNode(JsonNode? node, string currentPath, List<OSCData> resultList)
        {
            try
            {
                if (node is JsonObject obj)
                {
                    if (obj["TYPE"] != null && obj["VALUE"] is JsonArray jArray && jArray.Count > 0)
                    {
                        string typeString = obj["TYPE"]?.ToString() ?? string.Empty;
                        switch (typeString)
                        {
                            case "T":
                                if (jArray.Count > 0)
                                {
                                    if (jArray[0]?.GetValue<bool>() ?? false)
                                    {
                                        resultList.Add(new OSCData(currentPath, "T", true));
                                    }
                                    else
                                    {
                                        resultList.Add(new OSCData(currentPath, "F", false));
                                    }
                                }
                                break;
                            case "F":
                                resultList.Add(new OSCData(currentPath, typeString, false));
                                break;
                            case "s":
                                if (jArray.Count > 0)
                                {
                                    resultList.Add(new OSCData(currentPath, typeString, jArray[0]?.GetValue<string>() ?? string.Empty));
                                }
                                break;
                            case "i":
                                if (jArray.Count > 0)
                                {
                                    resultList.Add(new OSCData(currentPath, typeString, jArray[0]?.GetValue<int>() ?? 0));
                                }
                                break;
                            case "f":
                                if (jArray.Count > 0)
                                {
                                    if (!(jArray[0]?.ToString() == "NaN"))
                                    {
                                        resultList.Add(new OSCData(currentPath, typeString, jArray[0]?.GetValue<float>() ?? 0f));
                                    }
                                }
                                break;
                            case "ff":
                            case "fff":
                            case "ffff":
                            case "ffffff":
                                if (jArray.Count == 0 || jArray[0] is not JsonArray jArray1 || jArray1.Count == 0)
                                {
                                    break;
                                }

                                float[] floats = new float[jArray1.Count];
                                for (int i = 0; i < jArray1.Count; i++)
                                {
                                    floats[i] = jArray1[i]?.GetValue<float>() ?? 0f;
                                }

                                switch (floats.Length)
                                {
                                    case 2:
                                        resultList.Add(new OSCData(currentPath, typeString, new Vector2(floats[0], floats[1])));
                                        break;
                                    case 3:
                                        resultList.Add(new OSCData(currentPath, typeString, new Vector3(floats[0], floats[1], floats[2])));
                                        break;
                                    case 4:
                                        resultList.Add(new OSCData(currentPath, typeString, new Vector4(floats[0], floats[1], floats[2], floats[3])));
                                        break;
                                    case 6:
                                        resultList.Add(new OSCData(currentPath, typeString, new PoseData(floats[0], floats[1], floats[2], floats[3], floats[4], floats[5])));
                                        break;
                                }
                                break;
                        }
                    }
                    if (obj["CONTENTS"] is JsonObject contents)
                    {
                        foreach (var property in contents)
                        {
                            string nextPath = $"{currentPath}/{property.Key}";
                            TraverseNode(property.Value, nextPath, resultList);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine($"OSC Parse Error: {e.Message}");
            }
        }
    }
}

