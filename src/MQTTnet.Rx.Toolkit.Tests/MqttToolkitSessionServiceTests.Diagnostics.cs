// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.MessageChecks;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies observable diagnostics reach Toolkit consumers.</summary>
public sealed partial class MqttToolkitSessionServiceTests
{
    /// <summary>Checks that the broker and the client see an invalid payload, that it is one problem and that packets are traced.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PublishAsync_InvalidJson_ReportsBrokerAndClientDiagnosticsAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TestTimeoutSeconds));
        await using var service = new MqttToolkitSessionService { LibraryLogLevel = LibraryLogLevel.Verbose };
        var issues = new IssueLog(IssueLog.DefaultMaximumGroups);
        var inspector = new MessageInspector(issues, MessageInspector.DefaultMaximumTopics);
        var logs = new ConcurrentQueue<MqttLogEntry>();
        using var logSubscription = service.Log.SubscribePrimitives(logs.Enqueue);
        using var inspection = service.Messages.SubscribePrimitives(inspector.Inspect);
        using var messages = new Recording<ObservedMessage>(service.Messages);
        var port = LoopbackPorts.Take();
        await service.StartEmbeddedServerAsync(port, timeout.Token);
        await service.ConnectAsync(CreateExternalOptions(port), timeout.Token);
        await service.SubscribeAsync(ReconnectTopic, timeout.Token);
        await service.PublishAsync(
            new MqttApplicationMessageBuilder().WithTopic(ReconnectTopic).WithPayload("{invalid")
                .WithContentType("application/json").WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build(),
            timeout.Token);
        _ = await messages.WaitForAsync(static message => message.Origin == MessageOrigin.Broker, timeout.Token);
        _ = await messages.WaitForAsync(static message => message.Origin == MessageOrigin.Client, timeout.Token);
        var groups = issues.Read().Groups;
        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert.That(groups[0].Topic).IsEqualTo(ReconnectTopic);
        await Assert.That(groups[0].Kind).IsEqualTo(IssueKind.DeclaredFormat);
        await Assert.That(groups[0].ClientCount).IsEqualTo(1);
        await Assert.That(groups[0].BrokerCount).IsEqualTo(1);
        await Assert.That(groups[0].Count).IsEqualTo(1);
        await Assert.That(HasLog(logs, "MQTTnet client", "TX (")).IsTrue();
        await service.DisconnectAsync(timeout.Token);
        await service.StopEmbeddedServerAsync(timeout.Token);
    }

    /// <summary>Checks remote disconnect produces a warning and false connection state.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ConnectAsync_BrokerDisconnects_ReportsLostConnectionAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TestTimeoutSeconds));
        var port = LoopbackPorts.Take();
        using var broker = CreateExternalBroker(port);
        await broker.StartAsync();
        await using var service = new MqttToolkitSessionService();
        var disconnected = new TaskCompletionSource<MqttLogEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        var states = new ConcurrentQueue<bool>();
        using var stateSubscription = service.ObserveConnected(states.Enqueue);
        using var logSubscription = service.Log.SubscribePrimitives(log =>
        {
            if (log.Source == "Client" && log.Level == ToolkitLogLevel.Warning)
            {
                _ = disconnected.TrySetResult(log);
            }
        });
        await service.ConnectAsync(CreateExternalOptions(port), timeout.Token);
        await broker.DisconnectClientAsync("toolkit-external", new() { ReasonCode = MqttDisconnectReasonCode.AdministrativeAction });
        var warning = await disconnected.Task.WaitAsync(timeout.Token);
        await Assert.That(warning.Message).Contains("Disconnected:");
        await Assert.That(states.ToArray()[^1]).IsFalse();
        await service.DisconnectAsync(timeout.Token);
        await broker.StopAsync(new());
    }

    /// <summary>Checks authentication success is rejected locally because only the broker may send it.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SendEnhancedAuthenticationExchangeDataAsync_Success_RejectsClientOriginAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TestTimeoutSeconds));
        await using var service = new MqttToolkitSessionService();
        var port = LoopbackPorts.Take();
        await service.StartEmbeddedServerAsync(port, timeout.Token);
        await service.ConnectAsync(CreateExternalOptions(port), timeout.Token);
        await Assert.That(() => service.SendEnhancedAuthenticationExchangeDataAsync(
            new EnhancedAuthenticationStepViewModel { ReasonCode = MqttAuthenticateReasonCode.Success },
            timeout.Token))
            .Throws<InvalidOperationException>();
        await service.DisconnectAsync(timeout.Token);
        await service.StopEmbeddedServerAsync(timeout.Token);
    }
}
