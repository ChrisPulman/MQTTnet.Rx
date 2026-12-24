// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Server;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests.Devices;

/// <summary>Verifies the scan of retained messages against a broker.</summary>
public sealed class RetainedMessagesTests
{
    /// <summary>The longest duration of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The configuration topic of a device.</summary>
    private const string DeviceTopic = "homeassistant/sensor/a/config";

    /// <summary>Checks that a scan lists the messages, finds devices and leaves the open connection alone.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RetainedMessagesAreListedAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await RetainAsync(broker.Server, "b/value", "2");
        await RetainAsync(broker.Server, DeviceTopic, """{"stat_t":"b/value"}""");
        await using var host = new ToolkitModelHost();
        var retained = host.Model.RetainedMessages;
        var found = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Model.Devices.Devices.CollectionChanged += (_, _) => found.TrySetResult();
        host.Model.Connection.Port = broker.Port;
        host.Model.Connection.Host = "127.0.0.1";
        await retained.ScanCommand.Execute().FirstAsync(cancellationToken);
        await Assert.That(retained.Job.Status).IsEqualTo("Finished. Retained messages: 2.");
        await Assert.That(retained.Messages).Count().IsEqualTo(1 + 1);
        await Assert.That(retained.Messages[0]).IsEqualTo(new("b/value", 1, MqttQualityOfServiceLevel.AtMostOnce, "2"));
        await Assert.That(host.Session.Calls.Items).IsEmpty();
        await found.Task.WaitAsync(cancellationToken);
        await Assert.That(host.Model.Devices.Devices[0].Item.EntityCount).IsEqualTo(1);
    }

    /// <summary>Checks that a wrong topic filter is explained before a connection is opened.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task WrongFilterIsExplainedAsync()
    {
        await using var host = new ToolkitModelHost();
        var retained = host.Model.RetainedMessages;
        retained.TopicFilter = "a/#/b";
        await retained.ScanCommand.Execute().FirstAsync();
        await Assert.That(retained.Job.Status).StartsWith("Retained message scan failed: ");
        await retained.CancelCommand.Execute().FirstAsync();
        await Assert.That(retained.Messages).IsEmpty();
    }

    /// <summary>Checks that live messages do not extend a scan and that the quiet period ends it.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task QuietPeriodEndsScanAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await RetainAsync(broker.Server, "a", "1");
        var clock = new ManualTimeProvider();
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scanner = new RetainedMessageScanner(_ => received.TrySetResult(), RetainedMessageScanner.MaximumMessages, clock);
        var scan = scanner.RunAsync(LoopbackBroker.CreateOptions(broker.Port).Build(), "#", cancellationToken);
        await received.Task.WaitAsync(cancellationToken);
        await broker.Server.InjectApplicationMessage(new(new() { Topic = "live" }), cancellationToken);
        while (!scan.IsCompleted)
        {
            clock.Advance(RetainedMessageScanner.QuietPeriod);
            await Task.Yield();
        }

        await Assert.That(await scan).IsEqualTo(1);
    }

    /// <summary>Checks that a refused connection is explained.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RefusedConnectionIsExplainedAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static server => server.ValidatingConnectionAsync += static args =>
        {
            args.ReasonCode = MqttConnectReasonCode.NotAuthorized;
            return Task.CompletedTask;
        });
        await Assert.That(() => ScanAsync(broker, cancellationToken))
            .Throws<InvalidOperationException>()
            .WithMessage("The broker refused the connection: NotAuthorized (check the access rules of the broker).");
    }

    /// <summary>Checks that a refused topic filter is explained.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RefusedFilterIsExplainedAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static server => server.InterceptingSubscriptionAsync += static args =>
        {
            args.Response.ReasonCode = MqttSubscribeReasonCode.NotAuthorized;
            return Task.CompletedTask;
        });
        await Assert.That(() => ScanAsync(broker, cancellationToken))
            .Throws<InvalidOperationException>()
            .WithMessage("The broker refused '#': NotAuthorized (check the access rules of the broker).");
    }

    /// <summary>Checks that a lost connection ends the scan with an explanation.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task LostConnectionIsExplainedAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        var clock = new ManualTimeProvider();
        var scanner = new RetainedMessageScanner(static _ => { }, RetainedMessageScanner.MaximumMessages, clock);
        var scan = scanner.RunAsync(LoopbackBroker.CreateOptions(broker.Port).Build(), "#", cancellationToken);
        await clock.WaitForTimerAsync(RetainedMessageScanner.QuietPeriod, cancellationToken);
        await broker.Server.StopAsync(new());
        await Assert.That(() => scan)
            .Throws<InvalidOperationException>()
            .WithMessageContaining("The connection was lost: ");
    }

    /// <summary>Checks that a scan ends at its limit without waiting for the quiet period.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task LargeBrokerIsLimitedAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await RetainAsync(broker.Server, "a", "1");
        await RetainAsync(broker.Server, "b", "1");
        var clock = new ManualTimeProvider();
        var scanner = new RetainedMessageScanner(static _ => { }, 1, clock);
        await Assert.That(await scanner.RunAsync(LoopbackBroker.CreateOptions(broker.Port).Build(), "#", cancellationToken)).IsEqualTo(1);
    }

    /// <summary>Checks which messages belong to a scan.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OtherMessagesAreIgnoredAsync()
    {
        List<string> topics = [];
        var scanner = new RetainedMessageScanner(message => topics.Add(message.Topic), 1, TimeProvider.System);
        await using var timer = new ManualTimeProvider().CreateTimer(static _ => { }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        scanner.Receive(new() { Topic = "live" }, timer);
        scanner.Receive(new() { Topic = "first", Retain = true }, timer);
        scanner.Receive(new() { Topic = "second", Retain = true }, timer);
        await Assert.That(string.Join(' ', topics)).IsEqualTo("first");
    }

    /// <summary>Checks that the list is limited while every message is still examined for devices.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ListIsLimitedAsync()
    {
        var observed = 0;
        await using var context = new ToolkitContext(new FakeToolkitSession(), TimeProvider.System, static action => action());
        using var connection = new ConnectionOptionsViewModel();
        using var retained = new RetainedMessagesViewModel(context, () => connection, _ => observed++);
        List<RetainedMessage> rows = [];
        for (var index = 0; index <= RetainedMessagesViewModel.MaximumRows; index++)
        {
            retained.Add(rows, new() { Topic = "a", Retain = true });
        }

        await Assert.That(rows).Count().IsEqualTo(RetainedMessagesViewModel.MaximumRows);
        await Assert.That(observed).IsEqualTo(RetainedMessagesViewModel.MaximumRows + 1);
        await Assert.That(retained.Job.Status).IsEqualTo("Scanning. Retained messages: 5000.");
    }

    /// <summary>Checks the description of a result.</summary>
    /// <param name="count">The number of messages.</param>
    /// <param name="expected">The end of the description.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(RetainedMessagesViewModel.MaximumRows, "messages: 5000.")]
    [Arguments(RetainedMessagesViewModel.MaximumRows + 1, "messages: 5001. The list shows the first 5000.")]
    [Arguments(RetainedMessageScanner.MaximumMessages, "Use a narrower topic filter to see the others.")]
    public async Task ResultIsDescribedAsync(int count, string expected) =>
        await Assert.That(RetainedMessagesViewModel.Describe(count)).EndsWith(expected);

    /// <summary>Stores a retained message in a broker.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <returns>A task that completes when the broker has the message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task RetainAsync(MqttServer server, string topic, string payload) =>
        server.InjectApplicationMessage(new(new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(payload).WithRetainFlag().Build()), CancellationToken.None);

    /// <summary>Runs a scan with the system clock.</summary>
    /// <param name="broker">The broker.</param>
    /// <param name="cancellationToken">Cancels the scan.</param>
    /// <returns>The number of messages.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<int> ScanAsync(LoopbackBroker broker, CancellationToken cancellationToken) =>
        new RetainedMessageScanner(static _ => { }, RetainedMessageScanner.MaximumMessages, TimeProvider.System).RunAsync(LoopbackBroker.CreateOptions(broker.Port).Build(), "#", cancellationToken);
}
