// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using MQTTnet.Rx.Toolkit.Discovery;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests.Discovery;

/// <summary>Verifies the search for brokers in the workspace.</summary>
public sealed class BrokerDiscoveryViewModelTests
{
    /// <summary>The address of the servers.</summary>
    private const string Host = "127.0.0.1";

    /// <summary>An address that no computer owns.</summary>
    private const string ForeignAddress = "192.0.2.1";

    /// <summary>The prefix of the test subnets.</summary>
    private const int Prefix = 30;

    /// <summary>Checks that a scan finds a broker and that the connection settings can use it.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FoundBrokerCanBeUsedAsync()
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var context = CreateContext();
        await using var other = new LoopbackListener([0]);
        await using var host = new ToolkitModelHost();
        using var discovery = new BrokerDiscoveryViewModel(context, () => new(host.Model.Connection, host.Model.Subscription), static () => [new(IPAddress.Parse(ForeignAddress), Prefix)]);
        var connection = host.Model.Connection;
        connection.Password = "p4ss";
        connection.TransportMode = MqttTransportMode.WebSocket;
        connection.UseTls = true;
        connection.KeepAliveSeconds++;
        var keepAlive = connection.KeepAliveSeconds;
        await discovery.UseBrokerCommand.Execute().FirstAsync();
        await Assert.That(discovery.Job.Status).IsEqualTo("Select a broker first.");
        discovery.Hosts = Host;
        discovery.Ports = string.Create(CultureInfo.InvariantCulture, $"{broker.Port}, {other.Port}, {LoopbackBroker.FindPort()}");
        await discovery.ScanHostsCommand.Execute().FirstAsync();
        await Assert.That(discovery.Job.Status).IsEqualTo("Finished. Checked 3 of 3 ports. Brokers: 1. Other open ports: 1.");
        discovery.SelectedBroker = discovery.Brokers[0];
        discovery.Browse = (_, _) => Task.FromResult<List<DiscoveredBroker>>([new(Host, broker.Port, ProbeTransport.Tcp, "Line 1", "mDNS", string.Empty)]);
        await discovery.ScanHostsCommand.Execute().FirstAsync();
        await discovery.FindAnnouncedCommand.Execute().FirstAsync();
        await Assert.That(discovery.Brokers).Count().IsEqualTo(1);
        await Assert.That(discovery.SelectedBroker).IsSameReferenceAs(discovery.Brokers[0]);
        await Assert.That(discovery.SelectedBroker!.Name).IsEqualTo("Line 1");
        await discovery.UseBrokerCommand.Execute().FirstAsync();
        await Assert.That(discovery.Job.Status).StartsWith($"The connection settings now use {Host}:{broker.Port}.");
        await Assert.That(connection.TransportMode).IsEqualTo(MqttTransportMode.Tcp);
        await Assert.That(connection.Port).IsEqualTo(broker.Port);
        await Assert.That(connection.UseTls).IsFalse();
        await Assert.That(connection.StartEmbeddedServer).IsFalse();
        await Assert.That(connection.Password).IsEmpty();
        await Assert.That(connection.KeepAliveSeconds).IsEqualTo(keepAlive);
        await Assert.That(host.Session.Calls.Items).IsEmpty();
        await discovery.ClearCommand.Execute().FirstAsync();
        await Assert.That(discovery.Brokers).IsEmpty();
    }

    /// <summary>Checks the settings for a broker behind a WebSocket.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task WebSocketBrokerSetsAddressAsync()
    {
        const int port = 8084;
        await using var host = new ToolkitModelHost();
        host.Model.Discovery.SelectedBroker = new("gateway", port, ProbeTransport.SecureWebSocket, string.Empty, string.Empty, string.Empty);
        await host.Model.Discovery.UseBrokerCommand.Execute().FirstAsync();
        await Assert.That(host.Model.Connection.WebSocketUri).IsEqualTo("wss://gateway:8084/mqtt");
        await Assert.That(host.Model.Connection.TransportMode).IsEqualTo(MqttTransportMode.WebSocket);
        await Assert.That(host.Model.Connection.UseTls).IsTrue();
    }

    /// <summary>Checks that invalid input is explained and that a subnet is scanned only when one is selected.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnusableInputIsExplainedAsync()
    {
        await using var context = CreateContext();
        using var connection = new ConnectionOptionsViewModel();
        using var isolated = new BrokerDiscoveryViewModel(context, () => new(connection, new()), static () => []);
        await Assert.That(isolated.SelectedSubnet).IsNull();
        await isolated.ScanSubnetCommand.Execute().FirstAsync();
        await Assert.That(isolated.Job.Status).StartsWith("Broker search failed: Enter 1 to 1024 hosts");
        await isolated.FindAnnouncedCommand.Execute().FirstAsync();
        await Assert.That(isolated.Job.Status).IsEqualTo("This computer has no IPv4 network connection.");
        await isolated.CancelCommand.Execute().FirstAsync();
        await Assert.That(isolated.Brokers).IsEmpty();
    }

    /// <summary>Checks that the selected subnet is scanned.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SelectedSubnetIsScannedAsync()
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var context = CreateContext();
        using var connection = new ConnectionOptionsViewModel();
        using var discovery = new BrokerDiscoveryViewModel(context, () => new(connection, new()), static () => [new(IPAddress.Parse("10.0.0.5"), Prefix)]);
        await Assert.That(discovery.SelectedSubnet).IsEqualTo("10.0.0.4/30");
        discovery.ShowAnswers(1);
        await Assert.That(discovery.Job.Status).IsEqualTo("Searching. Answers received: 1.");
        discovery.SelectedSubnet = "127.0.0.1/32";
        discovery.Ports = broker.Port.ToString(CultureInfo.InvariantCulture);
        await discovery.ScanSubnetCommand.Execute().FirstAsync();
        await Assert.That(discovery.Brokers[0].Host).IsEqualTo(Host);
    }

    /// <summary>Checks that announced brokers are listed and that a flood is limited.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task AnnouncedBrokersAreListedAsync()
    {
        await using var context = CreateContext();
        using var connection = new ConnectionOptionsViewModel();
        List<DiscoveredBroker> found = [];
        using var discovery = new BrokerDiscoveryViewModel(context, () => new(connection, new()), static () => [new(IPAddress.Parse(ForeignAddress), Prefix)])
        {
            Browse = (_, _) => Task.FromResult(found),
        };
        await discovery.FindAnnouncedCommand.Execute().FirstAsync();
        await Assert.That(discovery.Job.Status).StartsWith("No broker announces itself");
        for (var port = 1; port <= BrokerDiscoveryViewModel.MaximumBrokers + 1; port++)
        {
            found.Add(new("gateway", port, ProbeTransport.Tcp, string.Empty, string.Empty, string.Empty));
        }

        await discovery.FindAnnouncedCommand.Execute().FirstAsync();
        await Assert.That(discovery.Job.Status).IsEqualTo("Found 501 announced brokers.");
        await Assert.That(discovery.Brokers).Count().IsEqualTo(BrokerDiscoveryViewModel.MaximumBrokers);
        await Assert.That(context.Log.Entries).Count().IsEqualTo(1);
        await Assert.That(context.Log.Entries[0].Message).StartsWith("The list is full with 500 brokers.");
    }

    /// <summary>Checks that the final status contains results that the UI thread has not shown yet.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FinalStatusIsCompleteAsync()
    {
        const string expected = "Finished. Checked 1 of 1 ports. Brokers: 1. Other open ports: 0.";
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        ConcurrentQueue<Action> updates = [];
        await using var context = new ToolkitContext(new FakeToolkitSession(), TimeProvider.System, updates.Enqueue);
        using var connection = new ConnectionOptionsViewModel();
        using var discovery = new BrokerDiscoveryViewModel(context, () => new(connection, new()), static () => []);
        discovery.Hosts = Host;
        discovery.Ports = broker.Port.ToString(CultureInfo.InvariantCulture);
        await discovery.ScanHostsCommand.Execute().FirstAsync();
        while (updates.TryDequeue(out var update))
        {
            update();
        }

        await Assert.That(discovery.Job.Status).IsEqualTo(expected);
        await Assert.That(discovery.Brokers).Count().IsEqualTo(1);
    }

    /// <summary>Checks that a computer whose network connections do not work gets an explanation.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnusableNetworkIsExplainedAsync()
    {
        await using var context = CreateContext();
        using var connection = new ConnectionOptionsViewModel();
        using var discovery = new BrokerDiscoveryViewModel(context, () => new(connection, new()), static () => [new(IPAddress.Parse(ForeignAddress), Prefix)]);
        await discovery.FindAnnouncedCommand.Execute().FirstAsync();
        await Assert.That(discovery.Job.Status).StartsWith("Broker search failed: ");
    }

    /// <summary>Creates shared services whose UI callbacks run at once.</summary>
    /// <returns>The services.</returns>
    private static ToolkitContext CreateContext() => new(new FakeToolkitSession(), TimeProvider.System, static action => action());
}
