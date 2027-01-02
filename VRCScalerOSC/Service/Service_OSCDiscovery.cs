using System.Diagnostics;
using System.Net;
using MeaMod.DNS.Model;
using MeaMod.DNS.Multicast;
using VRC.OSCQuery;

namespace VRCScalerOSC.Service
{
    /// <summary>
    /// mDNS discovery for OSCQuery. Replaces the library's MeaModDiscovery, which does not tell other
    /// applications that a service has gone and never releases its MulticastService.
    /// </summary>
    public sealed class Service_OSCDiscovery : IDiscovery
    {
        private readonly MulticastService _mdns = new() { UseIpv6 = false, IgnoreDuplicateMessages = true };
        private readonly ServiceDiscovery _discovery;
        private readonly Dictionary<OSCQueryServiceProfile, ServiceProfile> _advertised = [];
        private readonly HashSet<OSCQueryServiceProfile> _oscQueryServices = [];
        private readonly HashSet<OSCQueryServiceProfile> _oscServices = [];
        private readonly Lock _lock = new();
        private bool _disposed = false;

        public event Action<OSCQueryServiceProfile>? OnOscServiceAdded;
        public event Action<OSCQueryServiceProfile>? OnOscQueryServiceAdded;

        /// <summary>Prepares the discovery. Nothing is sent before <see cref="Start"/>.</summary>
        public Service_OSCDiscovery()
        {
            _discovery = new ServiceDiscovery(_mdns);
            _mdns.NetworkInterfaceDiscovered += (sender, e) => RefreshServices();
            _mdns.AnswerReceived += Mdns_AnswerReceived;
        }

        /// <summary>Call after the event listeners are attached, so that no answer is missed.</summary>
        /// <remarks>
        /// Call again when the network has changed: this opens new sockets on the current network interfaces.
        /// The library follows network changes by itself only on Windows.
        /// </remarks>
        public void Start()
        {
            lock (_lock)
            {
                if (!_disposed)
                {
                    _mdns.Start();
                }
            }
        }

        /// <summary>Returns a copy of the OSCQuery services found so far.</summary>
        public HashSet<OSCQueryServiceProfile> GetOSCQueryServices() { lock (_lock) { return [.. _oscQueryServices]; } }

        /// <summary>Returns a copy of the OSC services found so far.</summary>
        public HashSet<OSCQueryServiceProfile> GetOSCServices() { lock (_lock) { return [.. _oscServices]; } }

        /// <summary>Asks the network for OSC and OSCQuery services. The answers arrive as events.</summary>
        public void RefreshServices()
        {
            _mdns.SendQuery(OSCQueryService._localOscUdpServiceName);
            _mdns.SendQuery(OSCQueryService._localOscJsonServiceName);
        }

        /// <summary>Announces a service of this application.</summary>
        public void Advertise(OSCQueryServiceProfile profile)
        {
            ServiceProfile service = new(profile.name, profile.GetServiceTypeString(), (ushort)profile.port, [profile.address]);
            lock (_lock)
            {
                _advertised.Add(profile, service);
            }
            _discovery.Advertise(service);
        }

        /// <summary>Tells the other applications that a service of this application has gone.</summary>
        public void Unadvertise(OSCQueryServiceProfile profile)
        {
            ServiceProfile? service;
            lock (_lock)
            {
                if (!_advertised.Remove(profile, out service))
                {
                    return;
                }
            }
            // Goodbye packet (RFC 6762 10.1): the pointer record with TTL 0. The SRV record is left out on purpose,
            // because applications using the VRChat library would take it for a newly added service.
            Message goodbye = new() { QR = true };
            goodbye.Answers.Add(new PTRRecord
            {
                Name = service.QualifiedServiceName,
                DomainName = service.FullyQualifiedName,
                TTL = TimeSpan.Zero
            });
            _mdns.SendAnswer(goodbye, checkDuplicate: false);
        }

        /// <summary>Says goodbye for all announced services and closes the sockets.</summary>
        public void Dispose()
        {
            OSCQueryServiceProfile[] profiles;
            lock (_lock)
            {
                if (_disposed)
                {
                    return;
                }
                _disposed = true;
                profiles = [.. _advertised.Keys];
            }
            // Stop answering queries first, so that nothing is announced again after the goodbye.
            _discovery.Dispose();
            foreach (OSCQueryServiceProfile profile in profiles)
            {
                try
                {
                    Unadvertise(profile);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"mDNS goodbye error: {ex.Message}");
                }
            }
            _mdns.Dispose();
        }

        /// <summary>Takes the address and the port from the answer. An answer without them, or a goodbye, is skipped.</summary>
        private void Mdns_AnswerReceived(object? sender, MessageEventArgs e)
        {
            try
            {
                Message message = e.Message;
                if (!message.Answers.Any(record => record.TTL > TimeSpan.Zero && OSCQueryService.MatchedNames.Contains(record.CanonicalName)))
                {
                    return;
                }
                IPAddress? address = message.AdditionalRecords.OfType<ARecord>().FirstOrDefault()?.Address;
                if (address == null)
                {
                    return;
                }
                foreach (SRVRecord record in message.AdditionalRecords.OfType<SRVRecord>())
                {
                    AddService(record, address);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"mDNS answer error: {ex.Message}");
            }
        }

        private void AddService(SRVRecord record, IPAddress address)
        {
            string name = record.Name.Labels[0];
            string type = string.Join(".", record.Name.Labels.Skip(1));
            if (type == OSCQueryService._localOscUdpServiceName)
            {
                OSCQueryServiceProfile profile = new(name, address, record.Port, OSCQueryServiceProfile.ServiceType.OSC);
                bool isNew;
                lock (_lock)
                {
                    isNew = !_disposed && !_advertised.ContainsKey(profile) && _oscServices.Add(profile);
                }
                if (isNew)
                {
                    OnOscServiceAdded?.Invoke(profile);
                }
            }
            else if (type == OSCQueryService._localOscJsonServiceName)
            {
                OSCQueryServiceProfile profile = new(name, address, record.Port, OSCQueryServiceProfile.ServiceType.OSCQuery);
                lock (_lock)
                {
                    if (_disposed || _advertised.ContainsKey(profile))
                    {
                        return;
                    }
                    _oscQueryServices.Add(profile);
                }
                // Raised for every answer, as in the library: the controller uses it to read the avatar data again.
                OnOscQueryServiceAdded?.Invoke(profile);
            }
        }
    }
}
