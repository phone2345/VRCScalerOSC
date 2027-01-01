using System.Net;
using System.Net.Sockets;
using Android.Util;

namespace VRCScalerOSC_Android
{
    /// <summary>
    /// Keeps the receive port open after the service has stopped, for as long as Android keeps the process.
    /// VRChat goes on sending to a program that has said goodbye. When the port is closed, its sending fails and
    /// it stops sending OSC to every program until it is restarted ("OSC sending failed too often").
    /// </summary>
    internal static class PortKeeper
    {
        private const string Tag = "VRCScalerOSC";
        private static readonly Lock _lock = new();
        private static UdpClient? _udp;

        /// <summary>The port kept open, or 0.</summary>
        public static int Port { get; private set; }

        /// <summary>Call while the receiver still has the port, so that it is never closed in between.</summary>
        public static void Keep(int port)
        {
            lock (_lock)
            {
                Release();
                UdpClient udp = new();
                try
                {
                    // The receiver sets this too, which lets both have the port. Nobody reads this one: Android
                    // drops what does not fit in its buffer, without an error for the sender.
                    udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, port));
                    _udp = udp;
                    Port = port;
                    Log.Info(Tag, $"Port {port} is kept open for VRChat");
                }
                catch (SocketException ex)
                {
                    udp.Dispose();
                    Log.Warn(Tag, $"Port {port} could not be kept open: {ex.Message}");
                }
            }
        }

        /// <summary>Call after the receiver has opened the port again.</summary>
        public static void Release()
        {
            lock (_lock)
            {
                _udp?.Dispose();
                _udp = null;
                Port = 0;
            }
        }
    }
}
