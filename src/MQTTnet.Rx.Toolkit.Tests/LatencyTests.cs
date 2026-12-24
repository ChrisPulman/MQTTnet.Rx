// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Latency;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Packets;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the latency measurement without a window.</summary>
public sealed class LatencyTests
{
    /// <summary>The recorded call that begins a round trip.</summary>
    private const string PublishCall = $"Publish {LatencyProbe.TopicPrefix}";

    /// <summary>The recorded call that removes the private topic.</summary>
    private const string UnsubscribeCall = $"Unsubscribe {LatencyProbe.TopicPrefix}";

    /// <summary>The final state of a stopped measurement.</summary>
    private const string Stopped = "Stopped.";

    /// <summary>The time limit of a test.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>The pause between two measurements.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>Checks that PINGREQ is measured until the user stops, and that the table and the statistics are bounded.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PingIsMeasuredRepeatedlyAsync()
    {
        const int calls = LatencyViewModel.MaximumSamples + 2;
        using var timeout = new CancellationTokenSource(Limit);
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Session.Latency;
        await Assert.That(GetStatistic(model, "Average")).IsEqualTo("-");
        model.SelectedMethod = null;
        var run = model.StartCommand.Execute().FirstAsync();
        await Assert.That(model.IsRunning).IsTrue();
        await Assert.That(model.Status).IsEqualTo("Ping, started at 00:00:00. The numbers cover the latest 1000 answers.");
        await model.StartCommand.Execute().FirstAsync();
        for (var index = 0; index < LatencyViewModel.MaximumSamples; index++)
        {
            await clock.WaitForTimerAsync(Interval, timeout.Token);
            clock.Advance(Interval);
        }

        await clock.WaitForTimerAsync(Interval, timeout.Token);
        await Assert.That(model.Samples).Count().IsEqualTo(LatencyViewModel.MaximumSamples);
        await Assert.That(model.Samples[0].Number).IsEqualTo(LatencyViewModel.MaximumSamples + 1);
        await Assert.That(model.Samples[0].DurationText).IsEqualTo("1.0 ms");
        await Assert.That(GetStatistic(model, "Answered")).IsEqualTo("501");
        await Assert.That(GetStatistic(model, "Average")).IsEqualTo("1.0 ms");
        await model.StopCommand.Execute().FirstAsync();
        _ = await run;
        await Assert.That(model.IsRunning).IsFalse();
        await Assert.That(model.Status).IsEqualTo(Stopped);
        await Assert.That(host.Session.Calls.Items).Count().IsEqualTo(calls);
        await model.StopCommand.Execute().FirstAsync();
        using var storage = new FakeStorage();
        await model.ExportCommand.Execute(storage.Provider).FirstAsync();
        await Assert.That(storage.Text).Contains("Number,Time,Duration (ms),Result\r\n2,2026-01-01T00:00:01.0000000+00:00,1,Answered\r\n");
    }

    /// <summary>Checks that only the matching message ends a round trip, and that a missing one is lost.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RoundTripNeedsItsOwnMessageAsync()
    {
        const int delay = 20;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Session.Latency;
        var session = host.Session;
        session.OnCall = (call, _) =>
        {
            if (!call.StartsWith(PublishCall, StringComparison.Ordinal))
            {
                return Task.CompletedTask;
            }

            var message = session.Published.Last;
            var isLost = message.Payload.FirstSpan[0] == (byte)'2';
            clock.Advance(TimeSpan.FromMilliseconds(delay));
            Receive(session, new() { Topic = message.Topic, Payload = new([1]) }, MessageOrigin.Client);
            Receive(session, message, MessageOrigin.Broker);
            Receive(session, new() { Topic = "other", Payload = message.Payload }, MessageOrigin.Client);
            clock.Advance(TimeSpan.FromMilliseconds(delay));
            if (!isLost)
            {
                Receive(session, message, MessageOrigin.Client);
            }

            return Task.CompletedTask;
        };
        model.SelectedMethod = model.Methods[^1];
        model.PayloadSize = delay;
        using var timeout = new CancellationTokenSource(Limit);
        var run = model.StartCommand.Execute().FirstAsync();
        await clock.WaitForTimerAsync(Interval, timeout.Token);
        await Assert.That(model.Samples[0].DurationText).IsEqualTo("40.0 ms");
        await Assert.That(session.Published.Last.QualityOfServiceLevel).IsEqualTo(MqttQualityOfServiceLevel.ExactlyOnce);
        await Assert.That(session.Published.Last.Payload.Length).IsEqualTo(delay);
        clock.Advance(Interval);
        await clock.WaitForTimerAsync(LatencyViewModel.AnswerLimit, timeout.Token);
        clock.Advance(LatencyViewModel.AnswerLimit);
        await clock.WaitForTimerAsync(Interval, timeout.Token);
        await Assert.That(model.Samples[0].IsLost).IsTrue();
        await Assert.That(model.Samples[0].DurationText).IsEmpty();
        await Assert.That(model.Samples[0].Result).IsEqualTo("The exchange timed out after 5 s without an answer from the broker.");
        await Assert.That(GetStatistic(model, "Lost")).IsEqualTo("1");
        session.Outputs.ReportConnection(ConnectionState.Disconnected, "ConnectionLost", null, 0);
        await Assert.That(model.IsRunning).IsTrue();
        await session.DisconnectAsync(timeout.Token);
        _ = await run;
        await Assert.That(model.Status).IsEqualTo("Stopped, because the client disconnected.");
    }

    /// <summary>Checks that the private topic is removed after a measurement, also when the broker cannot be reached.</summary>
    /// <param name="isConnected">Whether the broker answers.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task PrivateTopicIsRemovedAsync(bool isConnected)
    {
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var model = host.Model.Session.Latency;
        var session = host.Session;
        _ = await session.SubscribeAsync("plant/#", CancellationToken.None);
        session.OnCall = (call, _) =>
        {
            if (call.StartsWith(PublishCall, StringComparison.Ordinal))
            {
                Receive(session, session.Published.Last, MessageOrigin.Client);
            }

            return isConnected || !call.StartsWith(UnsubscribeCall, StringComparison.Ordinal)
                ? Task.CompletedTask
                : Task.FromException(new InvalidOperationException("Not connected."));
        };
        model.SelectedMethod = model.Methods[1];
        var run = model.StartCommand.Execute().FirstAsync();
        await Assert.That(session.Subscriptions.Entries).Count().IsEqualTo(1 + 1);
        await model.StopCommand.Execute().FirstAsync();
        _ = await run;
        await Assert.That(session.Calls.Last).StartsWith(UnsubscribeCall);
        await Assert.That(session.Subscriptions.Entries).Count().IsEqualTo(1);
    }

    /// <summary>Checks that a measurement without a connection explains why it does not start.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingConnectionIsExplainedAsync()
    {
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var model = host.Model.Session.Latency;
        host.Session.OnCall = static (_, _) => Task.FromException(new InvalidOperationException("Connect first."));
        await model.StartCommand.Execute().FirstAsync();
        await Assert.That(model.Status).IsEqualTo("The measurement could not start. Connect first.");
        await Assert.That(model.IsRunning).IsFalse();
        await Assert.That(model.Samples).IsEmpty();
    }

    /// <summary>Checks that closing the window ends a running measurement.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ClosingEndsMeasurementAsync()
    {
        var host = new ToolkitModelHost(new ManualTimeProvider());
        var model = host.Model.Session.Latency;
        var run = model.StartCommand.Execute().FirstAsync();
        await Assert.That(model.IsRunning).IsTrue();
        await host.DisposeAsync();
        _ = await run;
        await Assert.That(model.IsRunning).IsFalse();
    }

    /// <summary>Checks that stopping does not wait for a missing answer.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task StoppingEndsWaitAsync()
    {
        await using var host = new ToolkitModelHost(new ManualTimeProvider());
        var model = host.Model.Session.Latency;
        host.Session.OnCall = (_, cancellationToken) => host.Session.Calls.Items.Length == 1 ? Task.CompletedTask : Task.Delay(Timeout.Infinite, cancellationToken);
        var run = model.StartCommand.Execute().FirstAsync();
        await Assert.That(model.IsRunning).IsTrue();
        await model.StopCommand.Execute().FirstAsync();
        _ = await run;
        await Assert.That(model.Status).IsEqualTo(Stopped);
        await Assert.That(model.Samples).IsEmpty();
    }

    /// <summary>Checks every exchange with a real broker.</summary>
    /// <param name="method">The index of the exchange.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    public async Task RealBrokerIsMeasuredAsync(int method)
    {
        const int samples = 3;
        using var timeout = new CancellationTokenSource(Limit);
        var session = new MqttToolkitSessionService();
        await using var context = new ToolkitContext(session, TimeProvider.System, static action => action());
        using var log = new Recording<MqttLogEntry>(session.Log);
        using var model = new LatencyViewModel(context) { IntervalMilliseconds = 1 };
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await session.ConnectAsync(broker.CreateOptions().Build(), timeout.Token);
        var measured = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        model.Samples.CollectionChanged += (_, change) =>
        {
            if (change.Action == NotifyCollectionChangedAction.Add && model.Samples.Count == samples)
            {
                _ = measured.TrySetResult();
            }
        };
        model.SelectedMethod = model.Methods[method];
        var run = model.StartCommand.Execute().FirstAsync();
        await measured.Task.WaitAsync(timeout.Token);
        await model.StopCommand.Execute().FirstAsync();
        _ = await run;
        await Assert.That(model.Samples[^1].IsLost).IsFalse();
        await Assert.That(model.Samples[^1].Duration!.Value).IsGreaterThan(TimeSpan.Zero);
        await Assert.That(session.Subscriptions.Entries).IsEmpty();
        foreach (var entry in log.Items)
        {
            await Assert.That(entry.Source).IsNotEqualTo("Publish");
        }
    }

    /// <summary>Gets a value of the statistics.</summary>
    /// <param name="model">The measurement.</param>
    /// <param name="name">The name.</param>
    /// <returns>The value, or null when the name is missing.</returns>
    private static string? GetStatistic(LatencyViewModel model, string name)
    {
        foreach (var field in model.Statistics)
        {
            if (field.Name == name)
            {
                return field.Value;
            }
        }

        return null;
    }

    /// <summary>Lets a session receive a message.</summary>
    /// <param name="session">The session.</param>
    /// <param name="message">The message.</param>
    /// <param name="origin">The observer.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Receive(FakeToolkitSession session, MqttApplicationMessage message, MessageOrigin origin) =>
        session.Outputs.ReportMessage(new(session.Outputs.Snapshot(message, "test"), origin, null, null));
}
