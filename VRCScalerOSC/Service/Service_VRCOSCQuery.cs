using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using VRCScalerOSC.Model;

namespace VRCScalerOSC.Service
{

    /// <summary>
    /// Announces this application through OSCQuery, so that VRChat sends to its port, and finds VRChat to read the current avatar data.
    /// VRChat sends the positions of the head and the wrists only to an application that asks for them here.
    /// </summary>
    public class Service_VRCOSCQuery : IDisposable
    {
        private Service_OSCQueryServer? _service;
        private Service_OSCDiscovery? _discovery;
        private readonly System.Threading.Timer _networkChangedTimer;
        private readonly bool _receiveAvatarParameters;
        private readonly bool _receiveTracking;
        private readonly bool _receiveUserCamera;
        private readonly bool _receiveUserCameraPose;
        private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(5) };
        public int? TcpPort { get { return _service?.TcpPort; } }
        public int? OscPort { get { return _service?.OscPort; } }
        public string? HostIP { get { return _service?.HostIP.ToString(); } }
        public string? OscIP { get { return _service?.OscIP.ToString(); } }
        // Every VRChat that was found, by its service name.
        public Dictionary<string, OSCQueryServiceProfile> ProfileList = [];
        // Services that could not be reached. They are tried again after a restart or a network change.
        public List<string> IgnoreProfileList = [];
        public string? CurrentAvatarId = "";
        public delegate void EventHandler(OSCQueryServiceProfile? profile, List<OSCData> data);
        public event EventHandler? VRCDatareceived;

        /// <summary>Chooses what VRChat should send. Nothing is announced before <see cref="ReStart"/>.</summary>
        /// <param name="receiveAvatarParameters">/avatar/parameters with the values of the avatar menu, and the change of the avatar.</param>
        /// <param name="receiveTracking">/tracking/vrsystem, the positions of the head and the wrists.</param>
        /// <param name="receiveUserCamera">/usercamera without the pose.</param>
        /// <param name="receiveUserCameraPose">/usercamera/Pose, the position and rotation of the camera.</param>
        public Service_VRCOSCQuery(bool receiveAvatarParameters = true, bool receiveTracking = true, bool receiveUserCamera = true, bool receiveUserCameraPose = true)
        {
            _receiveAvatarParameters = receiveAvatarParameters;
            _receiveTracking = receiveTracking;
            _receiveUserCamera = receiveUserCamera;
            _receiveUserCameraPose = receiveUserCameraPose;
            _networkChangedTimer = new System.Threading.Timer(_ => RefreshNetwork(), null, Timeout.Infinite, Timeout.Infinite);
        }

        /// <summary>Stops the service for good.</summary>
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
                discovery.OnOscQueryServiceAdded += Service_OnOscQueryServiceAdded;
                _service = new Service_OSCQueryServer(serviceName, LocalIp, LocalIp, UdpPort <= 0 ? FindPortInRange(9010, 9100) : UdpPort);
                AddEndPoint(_service);
                _service.Start();
                discovery.Advertise(new OSCQueryServiceProfile(serviceName, LocalIp, _service.TcpPort, OSCQueryServiceProfile.ServiceType.OSCQuery));
                discovery.Advertise(new OSCQueryServiceProfile(serviceName, LocalIp, _service.OscPort, OSCQueryServiceProfile.ServiceType.OSC));
                discovery.Start();
                // MeaMod.DNS follows network changes on Windows, the Android app reports them itself.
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

        /// <summary>Whether the address belongs to this device: only then can a socket be bound to it.</summary>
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
        /// <summary>Says goodbye to the other applications and closes the service.</summary>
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
        /// A precaution against text searches with the rules of the system language. Thai ignores the "/" of a path, which closed
        /// the application with the VRChat.OSCQuery library used before. The threads and timers started meanwhile keep this culture.
        /// </summary>
        private sealed class InvariantCulture : IDisposable
        {
            private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
            /// <summary>Switches the current thread to the invariant culture.</summary>
            public InvariantCulture() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            /// <summary>Restores the culture of the thread.</summary>
            public void Dispose() => CultureInfo.CurrentCulture = _culture;
        }

        /// <summary>The addresses VRChat should send. An address has one type only, but VRChat sends the values below "*" with every type.</summary>
        private void AddEndPoint(Service_OSCQueryServer service)
        {
            // VRChat sends all parameters as soon as any address below /avatar is announced, so these belong together.
            if (_receiveAvatarParameters)
            {
                service.AddEndpoint("/avatar/change", "s", Service_OSCQueryServer.Access.WriteOnly);
                service.AddEndpoint("/avatar/parameters/*", "i", Service_OSCQueryServer.Access.ReadWrite);
                service.AddEndpoint("/avatar/eyeheightscalingallowed", "T", Service_OSCQueryServer.Access.WriteOnly);
            }
            if (_receiveTracking)
            {
                service.AddEndpoint("/tracking/vrsystem/head/pose", "ffffff", Service_OSCQueryServer.Access.WriteOnly);
                service.AddEndpoint("/tracking/vrsystem/leftwrist/pose", "ffffff", Service_OSCQueryServer.Access.WriteOnly);
                service.AddEndpoint("/tracking/vrsystem/rightwrist/pose", "ffffff", Service_OSCQueryServer.Access.WriteOnly);
            }
            service.AddEndpoint("/CtrlInput/LeftTriggerClick", "T", Service_OSCQueryServer.Access.ReadWrite, false);
            service.AddEndpoint("/CtrlInput/LeftGripClick", "T", Service_OSCQueryServer.Access.ReadWrite, false);
            service.AddEndpoint("/CtrlInput/RightTriggerClick", "T", Service_OSCQueryServer.Access.ReadWrite, false);
            service.AddEndpoint("/CtrlInput/RightGripClick", "T", Service_OSCQueryServer.Access.ReadWrite, false);
            if (_receiveUserCamera)
            {
                service.AddEndpoint("/usercamera/*", "i", Service_OSCQueryServer.Access.ReadWrite);
            }
            if (_receiveUserCameraPose)
            {
                service.AddEndpoint("/usercamera/Pose", "ffffff", Service_OSCQueryServer.Access.WriteOnly);
            }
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
            using UdpClient anyPort = new(new IPEndPoint(IPAddress.Any, 0));
            return ((IPEndPoint)anyPort.Client.LocalEndPoint!).Port;
        }

        /// <summary>Reads all current values of a VRChat over HTTP. Waits for the answer, so do not call it on the UI thread.</summary>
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
        /// <summary>Turns the JSON tree of OSCQuery into a list of messages. Nodes without a value are left out.</summary>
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

