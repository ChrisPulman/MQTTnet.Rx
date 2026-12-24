// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Collects DNS records and combines them into announced brokers. All members are thread-safe.</summary>
internal sealed class ServiceDirectory
{
    /// <summary>The name of this search in the results.</summary>
    internal const string Source = "mDNS";

    /// <summary>The service name of brokers without encryption.</summary>
    internal const string PlainService = "_mqtt._tcp.local";

    /// <summary>The service name of brokers with TLS.</summary>
    internal const string SecureService = "_secure-mqtt._tcp.local";

    /// <summary>Limits the number of stored records, so that a faulty device cannot fill the memory.</summary>
    internal const int MaximumRecords = 1000;

    /// <summary>Limits the number of questions in a query, so that it fits into one packet.</summary>
    internal const int MaximumQuestions = 20;

    /// <summary>Protects the records.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the records by name and type.</summary>
    private readonly Dictionary<string, DnsRecord> _records = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Adds records.</summary>
    /// <param name="records">The records.</param>
    internal void Add(List<DnsRecord> records)
    {
        lock (_gate)
        {
            foreach (var record in records)
            {
                if (record.Type == DnsRecord.Pointer && !IsSecureService(record.Name) && !string.Equals(record.Name, PlainService, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (_records.Count >= MaximumRecords)
                {
                    return;
                }

                // A service has many pointers, but each other name has one useful record of a type.
                _records[CreateKey(record.Type == DnsRecord.Pointer ? record.Value : record.Name, record.Type)] = record;
            }
        }
    }

    /// <summary>Creates a query for the services and for the records that are still missing.</summary>
    /// <returns>The query.</returns>
    internal byte[] CreateQuery()
    {
        var query = new DnsQuery();
        query.Add(PlainService, DnsRecord.Pointer);
        query.Add(SecureService, DnsRecord.Pointer);
        lock (_gate)
        {
            foreach (var record in _records.Values)
            {
                if (query.Count >= MaximumQuestions)
                {
                    break;
                }

                if (record.Type == DnsRecord.Pointer && Find(record.Value, DnsRecord.Service) is null)
                {
                    query.Add(record.Value, DnsRecord.Service);
                    query.Add(record.Value, DnsRecord.Text);
                }
                else if (record.Type == DnsRecord.Service && FindAddress(record.Value) is null)
                {
                    query.Add(record.Value, DnsRecord.Address);
                }
            }
        }

        return query.ToArray();
    }

    /// <summary>Lists the brokers with a known port.</summary>
    /// <returns>The brokers.</returns>
    internal List<DiscoveredBroker> GetBrokers()
    {
        List<DiscoveredBroker> brokers = [];
        lock (_gate)
        {
            foreach (var record in _records.Values)
            {
                if (record.Type == DnsRecord.Pointer && Find(record.Value, DnsRecord.Service) is { } service)
                {
                    brokers.Add(new(
                        FindAddress(service.Value) ?? service.Value,
                        service.Port,
                        IsSecureService(record.Name) ? ProbeTransport.Tls : ProbeTransport.Tcp,
                        GetInstanceName(record),
                        Source,
                        $"{service.Value}. {Find(record.Value, DnsRecord.Text)?.Value}".TrimEnd()));
                }
            }
        }

        return brokers;
    }

    /// <summary>Creates the key of a record.</summary>
    /// <param name="name">The name.</param>
    /// <param name="type">The type.</param>
    /// <returns>The key.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string CreateKey(string name, int type) => $"{type} {name}";

    /// <summary>Gets the name of a broker without the service name.</summary>
    /// <param name="pointer">The record that points to the broker.</param>
    /// <returns>The name for display.</returns>
    private static string GetInstanceName(DnsRecord pointer)
    {
        var suffix = $".{pointer.Name}";
        var name = pointer.Value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? pointer.Value[..^suffix.Length] : pointer.Value;
        return name.Replace("\\.", ".", StringComparison.Ordinal).Replace("\\\\", "\\", StringComparison.Ordinal);
    }

    /// <summary>Determines whether a service uses TLS.</summary>
    /// <param name="name">The service name.</param>
    /// <returns><see langword="true"/> for brokers with TLS.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsSecureService(string name) => string.Equals(name, SecureService, StringComparison.OrdinalIgnoreCase);

    /// <summary>Finds a record.</summary>
    /// <param name="name">The name.</param>
    /// <param name="type">The type.</param>
    /// <returns>The record, or null.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private DnsRecord? Find(string name, int type) => _records.GetValueOrDefault(CreateKey(name, type));

    /// <summary>Finds the address of a host.</summary>
    /// <param name="host">The host name.</param>
    /// <returns>The IPv4 address, otherwise the IPv6 address, or null.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private string? FindAddress(string host) => (Find(host, DnsRecord.Address) ?? Find(host, DnsRecord.AddressV6))?.Value;
}
