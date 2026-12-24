// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Discovery;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Profiles;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Finds brokers that announce themselves and brokers on hosts or private subnets that the user names.</summary>
internal sealed partial class BrokerDiscoveryViewModel : ViewModelBase, IDisposable
{
    /// <summary>Limits the number of displayed brokers.</summary>
    internal const int MaximumBrokers = 500;

    /// <summary>The shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Finds the current editors.</summary>
    private readonly Func<ProfileEditors> _getEditors;

    /// <summary>Lists the addresses of this computer.</summary>
    private readonly Func<List<LocalAddress>> _findAddresses;

    /// <summary>Stores the hosts entered by the user.</summary>
    [Reactive]
    private string _hosts = string.Empty;

    /// <summary>Stores the ports entered by the user.</summary>
    [Reactive]
    private string _ports = ProbePort.UsualPorts;

    /// <summary>Stores the selected broker.</summary>
    [Reactive]
    private DiscoveredBroker? _selectedBroker;

    /// <summary>Stores the selected subnet of this computer.</summary>
    [Reactive]
    private string? _selectedSubnet;

    /// <summary>Initializes a new instance of the <see cref="BrokerDiscoveryViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    /// <param name="getEditors">Finds the current editors.</param>
    /// <param name="findAddresses">Lists the addresses of this computer.</param>
    internal BrokerDiscoveryViewModel(ToolkitContext context, Func<ProfileEditors> getEditors, Func<List<LocalAddress>> findAddresses)
    {
        _context = context;
        _getEditors = getEditors;
        _findAddresses = findAddresses;
        Browse = new MulticastDnsBrowser(MulticastDnsBrowser.MulticastTarget, ShowAnswers, context.TimeProvider).RunAsync;
        Job = new(context, "Broker search", "Nothing is sent before you start a search. A scan connects without your credentials and disconnects at once.");
        Subnets = LocalAddress.GetSubnets(findAddresses());
        _selectedSubnet = Subnets.Count == 0 ? null : Subnets[0];
    }

    /// <summary>Gets the brokers found so far.</summary>
    public ObservableCollection<DiscoveredBroker> Brokers { get; } = [];

    /// <summary>Gets the running search.</summary>
    public BackgroundJob Job { get; }

    /// <summary>Gets the private subnets of this computer.</summary>
    public List<string> Subnets { get; }

    /// <summary>Gets or sets the function that searches for announced brokers with the addresses of the network connections.</summary>
    internal Func<List<IPAddress>, CancellationToken, Task<List<DiscoveredBroker>>> Browse { get; set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Job.Dispose();

    /// <summary>Shows that devices answer to the search for announced brokers.</summary>
    /// <param name="count">The number of answers.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void ShowAnswers(int count) => _context.Ui.Post(() => Job.Status = $"Searching. Answers received: {count.ToString(CultureInfo.CurrentCulture)}.");

    /// <summary>Adds a broker, or completes the entry of the same endpoint.</summary>
    /// <param name="broker">The broker.</param>
    private void Add(DiscoveredBroker broker)
    {
        var index = 0;
        while (index < Brokers.Count && !Brokers[index].IsSameEndpoint(broker))
        {
            index++;
        }

        if (index < Brokers.Count)
        {
            var merged = broker.Merge(Brokers[index]);
            if (merged == Brokers[index])
            {
                return;
            }

            var isSelected = Brokers[index] == SelectedBroker;
            Brokers[index] = merged;
            SelectedBroker = isSelected ? merged : SelectedBroker;
            return;
        }

        if (Brokers.Count >= MaximumBrokers)
        {
            return;
        }

        Brokers.Add(broker);
        if (Brokers.Count == MaximumBrokers)
        {
            _context.Log.Add(ToolkitLogLevel.Warning, "Broker search", $"The list is full with {MaximumBrokers} brokers. Clear it to show further ones.");
        }
    }

    /// <summary>Stops the running search. The brokers found so far stay in the list.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Cancel() => Job.Cancel();

    /// <summary>Removes all brokers from the list.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Clear() => Brokers.Clear();

    /// <summary>Asks the local networks for brokers that announce themselves.</summary>
    /// <returns>A task that completes when the search has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task FindAnnouncedAsync() => Job.RunAsync(async cancellationToken =>
    {
        var addresses = LocalAddress.GetNetworkAddresses(_findAddresses());
        if (addresses.Count == 0)
        {
            return "This computer has no IPv4 network connection.";
        }

        var brokers = await Browse(addresses, cancellationToken).ConfigureAwait(false);
        _context.Ui.Post(() => brokers.ForEach(Add));
        return brokers.Count == 0
            ? "No broker announces itself in the local networks. Many brokers do not support this; scan their host instead."
            : $"Found {brokers.Count.ToString(CultureInfo.CurrentCulture)} announced brokers.";
    });

    /// <summary>Checks the ports of hosts.</summary>
    /// <param name="hosts">The hosts or subnets.</param>
    /// <returns>A task that completes when the scan has finished.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ScanAsync(string hosts) => Job.RunAsync(async cancellationToken =>
    {
        var targets = HostList.Parse(hosts);
        var ports = ProbePort.Parse(Ports);
        var progress = new ScanProgress(targets.Count * ports.Count);
        using var scanner = new BrokerScanner(new BrokerIdentifier(_context.TimeProvider).CheckAsync, _context.TimeProvider);
        await scanner.RunAsync(targets, ports, Report, cancellationToken).ConfigureAwait(false);
        return $"Finished. {progress}";

        void Report(ProbeResult result)
        {
            // The UI thread shows the results later, so they are counted here to be complete in the final status.
            progress.Add(result);
            _context.Ui.Post(() => Show(result, progress));
        }
    });

    /// <summary>Checks the hosts entered by the user.</summary>
    /// <returns>A task that completes when the scan has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ScanHostsAsync() => ScanAsync(Hosts);

    /// <summary>Checks the selected subnet of this computer.</summary>
    /// <returns>A task that completes when the scan has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ScanSubnetAsync() => ScanAsync(SelectedSubnet ?? string.Empty);

    /// <summary>Shows the result of a check.</summary>
    /// <param name="result">The result.</param>
    /// <param name="progress">Counts the results.</param>
    private void Show(ProbeResult result, ScanProgress progress)
    {
        Job.Status = progress.ToString();
        if (result.Broker is { } broker)
        {
            Add(broker);
        }
    }

    /// <summary>Copies the selected broker into the connection settings. Secrets are removed, because they belong to the previous broker.</summary>
    [ReactiveCommand]
    private void UseBroker()
    {
        if (SelectedBroker is not { } broker)
        {
            Job.Status = "Select a broker first.";
            return;
        }

        var editors = _getEditors();
        ConnectionProfile.Capture(broker.Host, editors).WithoutSecrets().Apply(editors);
        var connection = editors.Connection;
        connection.TransportMode = broker.IsWebSocket ? MqttTransportMode.WebSocket : MqttTransportMode.Tcp;
        connection.Host = broker.Host;
        connection.Port = broker.Port;
        connection.UseTls = broker.IsSecure;
        connection.TlsTargetHost = string.Empty;
        connection.StartEmbeddedServer = false;
        if (broker.IsWebSocket)
        {
            connection.WebSocketUri = broker.WebSocketUri;
        }

        Job.Status = $"The connection settings now use {broker.Host}:{broker.Port.ToString(CultureInfo.InvariantCulture)}. Passwords and tokens were removed. Enter the login, then connect.";
    }
}
