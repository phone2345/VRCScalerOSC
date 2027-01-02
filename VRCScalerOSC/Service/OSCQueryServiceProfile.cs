using System.Net;

namespace VRCScalerOSC.Service
{
    /// <summary>A service announced through mDNS, for example a running VRChat. Two profiles with the same values are equal.</summary>
    /// <remarks>The names are those of the VRChat.OSCQuery library, so that projects using this core need no changes to them.</remarks>
    public sealed record OSCQueryServiceProfile(string name, IPAddress address, int port, OSCQueryServiceProfile.ServiceType serviceType)
    {
        public enum ServiceType
        {
            /// <summary>The HTTP server with the list of the addresses.</summary>
            OSCQuery,
            /// <summary>The UDP port that receives OSC.</summary>
            OSC
        }

        /// <summary>The type as it is announced, without the domain.</summary>
        public string GetServiceTypeString() => serviceType == ServiceType.OSC ? "_osc._udp" : "_oscjson._tcp";
    }
}
