// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Rx.Toolkit.Discovery;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Discovery;

/// <summary>Verifies the search for announced brokers with a responder on this computer.</summary>
public sealed class MulticastDnsBrowserTests
{
    /// <summary>Ends a test that waits too long.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The service label of a broker.</summary>
    private const string Service = "_mqtt";

    /// <summary>The broker name.</summary>
    private const string Instance = "Line 1";

    /// <summary>The host label.</summary>
    private const string Host = "gateway";

    /// <summary>An address that no computer owns.</summary>
    private static readonly IPAddress ForeignAddress = IPAddress.Parse("192.0.2.1");

    /// <summary>Checks that the search asks again and combines the answers.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task AnswersAreCombinedAsync(CancellationToken cancellationToken)
    {
        const int port = 1883;
        byte[][] answers =
        [
            new DnsResponse().AddPointer(Service, Instance).ToArray(),
            new DnsResponse().AddService(Service, Instance, Host, port).ToArray(),
            new DnsResponse().AddAddress(Host, "10.0.0.7").ToArray(),
            [0],
        ];
        using var responder = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        responder.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var clock = new ManualTimeProvider();
        using var processed = new SemaphoreSlim(0);
        var searching = new MulticastDnsBrowser((IPEndPoint)responder.LocalEndPoint!, _ => processed.Release(), clock)
            .RunAsync([ForeignAddress, IPAddress.Loopback], cancellationToken);
        var buffer = new byte[ushort.MaxValue];
        List<int> lengths = [];
        foreach (var answer in answers)
        {
            var query = await responder.ReceiveFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), cancellationToken);
            lengths.Add(query.ReceivedBytes);
            _ = await responder.SendToAsync(answer, query.RemoteEndPoint, cancellationToken);
            await clock.WaitForTimerAsync(MulticastDnsBrowser.QueryInterval, cancellationToken);
            await processed.WaitAsync(cancellationToken);
            clock.Advance(MulticastDnsBrowser.QueryInterval);
        }

        await Assert.That(await searching).IsEquivalentTo([new DiscoveredBroker("10.0.0.7", port, ProbeTransport.Tcp, Instance, "mDNS", "gateway.local.")]);
        await Assert.That(lengths).Count().IsEqualTo(MulticastDnsBrowser.QueryCount);
        await Assert.That(lengths[1]).IsGreaterThan(lengths[0]);
    }

    /// <summary>Checks that the search fails only when no network connection works.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task UnusableConnectionIsReportedAsync(CancellationToken cancellationToken)
    {
        var browser = new MulticastDnsBrowser(MulticastDnsBrowser.MulticastTarget, static _ => { }, TimeProvider.System);
        await Assert.That(await browser.RunAsync([], cancellationToken)).IsEmpty();
        await Assert.That(() => browser.RunAsync([ForeignAddress], cancellationToken)).Throws<SocketException>();
    }

    /// <summary>Checks that the search can be cancelled.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SearchCanBeCancelledAsync()
    {
        using var responder = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        responder.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var cancellation = new CancellationTokenSource();
        var searching = new MulticastDnsBrowser((IPEndPoint)responder.LocalEndPoint!, static _ => { }, new ManualTimeProvider()).RunAsync([IPAddress.Loopback], cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.That(() => searching).Throws<OperationCanceledException>();
    }
}
