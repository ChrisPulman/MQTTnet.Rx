// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Threading;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.Views;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the settings of the current connection in the window and with a real broker.</summary>
public sealed class SessionViewTests
{
    /// <summary>The name of the table.</summary>
    private const string Table = "SessionDataGrid";

    /// <summary>Checks the texts for every state of a connection.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [TestExecutor<ToolkitHeadlessExecutor>]
    public async Task ConnectionIsShownAsync()
    {
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        window.OpenTab("Session");
        var summary = window.FindNamed<TextBlock>("SessionSummaryTextBlock");
        await Assert.That(summary.Text).IsEqualTo("Not connected. The values appear after the first connection.");
        await Assert.That(window.FindNamed<DataGrid>(Table).IsVisible).IsFalse();
        Report(host, ConnectionState.Connected, new() { MaximumQoS = MqttQualityOfServiceLevel.ExactlyOnce });
        await Assert.That(window.FindNamed<DataGrid>(Table).IsVisible).IsTrue();
        await Assert.That(summary.Text).IsEqualTo("Connected since 00:00:00. The broker changes or limits the marked values.");
        Report(host, ConnectionState.Connected, new()
        {
            MaximumQoS = MqttQualityOfServiceLevel.ExactlyOnce,
            RetainAvailable = true,
            SharedSubscriptionAvailable = true,
            SubscriptionIdentifiersAvailable = true,
            WildcardSubscriptionAvailable = true,
        });
        await Assert.That(summary.Text).EndsWith("The broker accepts every requested value.");
        Report(host, ConnectionState.Disconnected, new());
        await Assert.That(summary.Text).IsEqualTo("Not connected. The values belong to the connection that was opened at 00:00:00.");
        Report(host, ConnectionState.Disconnected, new() { ResultCode = MqttClientConnectResultCode.Banned });
        await Assert.That(summary.Text).IsEqualTo("The broker refused the connection at 00:00:00.");
        await Assert.That(host.Model.Session.Values).Count().IsEqualTo(1);
        window.Close();
    }

    /// <summary>Checks that the limits of a real broker are logged, and that requests above them cause a warning.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LimitsOfRealBrokerCauseWarningsAsync()
    {
        const int timeoutSeconds = 30;
        const int packetSize = 60;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        await using var broker = await LoopbackBroker.StartAsync(static server => server.InterceptingOutboundPacketAsync += static args =>
        {
            if (args.Packet is MqttConnAckPacket answer)
            {
                answer.RetainAvailable = false;
                answer.MaximumPacketSize = packetSize;
            }

            return Task.CompletedTask;
        });
        await using var session = new MqttToolkitSessionService();
        using var log = new Recording<MqttLogEntry>(session.Log);
        await session.ConnectAsync(broker.CreateOptions().Build(), timeout.Token);
        _ = await session.PublishAsync(new() { Topic = "plant/value", Payload = new(new byte[packetSize]), Retain = true }, timeout.Token);
        await Assert.That(() => session.SubscribeAsync("$share/group/plant/#", timeout.Token)).Throws<InvalidOperationException>();
        await session.DisconnectAsync(timeout.Token);
        List<string> warnings = [];
        List<string> limits = [];
        foreach (var entry in log.Items)
        {
            if (entry.Level == ToolkitLogLevel.Warning)
            {
                warnings.Add(entry.Message);
            }

            if (entry.Message.StartsWith("The broker changes", StringComparison.Ordinal))
            {
                limits.Add(entry.Message);
            }
        }

        await Assert.That(limits).IsEquivalentTo(
        [
            "The broker changes or limits these values. Maximum packet size: 60 bytes; Retained messages: Not available; Shared subscriptions: Not available.",
        ]);
        await Assert.That(warnings).Contains("The broker does not store retained messages.");
        await Assert.That(warnings).Contains("The packet has 76 bytes but the broker accepts at most 60.");
        await Assert.That(warnings).Contains("The broker does not accept the shared subscription '$share/group/plant/#'.");
    }

    /// <summary>Reports an answered connection request.</summary>
    /// <param name="host">The tested window model.</param>
    /// <param name="state">The state after the answer.</param>
    /// <param name="result">The answer.</param>
    private static void Report(ToolkitModelHost host, ConnectionState state, MqttClientConnectResult result)
    {
        host.Session.LastConnect = new(DateTimeOffset.UnixEpoch, new() { ProtocolVersion = Formatter.MqttProtocolVersion.V500 }, result);
        host.Session.Outputs.ReportConnection(state, result.ResultCode.ToString(), null, 0);
        Dispatcher.UIThread.RunJobs();
    }
}
