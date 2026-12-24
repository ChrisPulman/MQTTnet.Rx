// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using ClientImplementation = MQTTnet.Rx.Client.Reactive.ResilientClient.Internal.ResilientMqttClient;
#else
using ClientImplementation = MQTTnet.Rx.Client.ResilientClient.Internal.ResilientMqttClient;
#endif
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that durations that no timer supports neither stop the resilient client nor make it busy.</summary>
[NotInParallel]
public sealed class ResilientTimerLimitTests
{
    /// <summary>The topic of the tests.</summary>
    private const string Topic = "timer/topic";

    /// <summary>A duration that every timer supports.</summary>
    private static readonly TimeSpan Supported = TimeSpan.FromSeconds(5);

    /// <summary>The scripted failure of a request.</summary>
    private static readonly MqttCommunicationException Outage = new("scripted outage");

    /// <summary>The longest duration that the client waits.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromMilliseconds(int.MaxValue);

    /// <summary>Unsupported durations become the nearest supported ones.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Limit_KeepsSupportedDurationsAsync()
    {
        await Assert.That(TimerLimits.Limit(Supported)).IsEqualTo(Supported);
        await Assert.That(TimerLimits.Limit(TimeSpan.Zero)).IsEqualTo(TimeSpan.Zero);
        await Assert.That(TimerLimits.Limit(Longest)).IsEqualTo(Longest);
        await Assert.That(TimerLimits.Limit(TimeSpan.MaxValue)).IsEqualTo(Longest);
        await Assert.That(TimerLimits.Limit(-Supported)).IsEqualTo(TimeSpan.Zero);
        await Assert.That(TimerLimits.Limit(Timeout.InfiniteTimeSpan)).IsEqualTo(Timeout.InfiniteTimeSpan);
    }

    /// <summary>The client waits between two connection checks and never for longer than a timer supports.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task CheckInterval_IsLimitedAsync()
    {
        await Assert.That(ClientImplementation.GetCheckInterval(CreateOptions(Supported))).IsEqualTo(Supported);
        await Assert.That(ClientImplementation.GetCheckInterval(CreateOptions(TimeSpan.MaxValue))).IsEqualTo(Longest);
        await Assert.That(ClientImplementation.GetCheckInterval(CreateOptions(TimeSpan.Zero))).IsPositive();
        await Assert.That(ClientImplementation.GetCheckInterval(CreateOptions(-Supported))).IsPositive();

        static ResilientMqttClientOptions CreateOptions(TimeSpan interval) => new() { ConnectionCheckInterval = interval };
    }

    /// <summary>The client sends a new subscription at once although it checks the connection very rarely.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LongCheckInterval_DoesNotDelaySubscriptionsAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);

        await client.StartAsync(Support.CreateOptions(static options => options.ConnectionCheckInterval = TimeSpan.MaxValue));
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.SubscribeAsync([new() { Topic = Topic }]);
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count == 1);
        await client.StopAsync();

        await Assert.That(transport.ConnectCount).IsEqualTo(1);
    }

    /// <summary>An endless reconnect delay does not become a busy loop.</summary>
    /// <param name="usesPolicy">Whether a reconnect policy sets the delay.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LongReconnectDelay_IsWaitedForAsync(bool usesPolicy)
    {
        var timeProvider = new RecordingTimeProvider();
        using var transport = new ScriptedMqttClient { ConnectHandler = static (_, _) => Task.FromException<MqttClientConnectResult>(Outage) };
        using var client = Support.CreateClient(transport);

        await client.StartAsync(Support.CreateOptions(options =>
        {
            options.TimeProvider = timeProvider;
            options.AutoReconnectDelay = TimeSpan.MaxValue;
            options.ReconnectPolicy = usesPolicy ? MqttReconnectPolicy.Fixed(TimeSpan.MaxValue, 0) : null;
        }));
        await Support.WaitUntilAsync(() => transport.ConnectCount > 1);
        await client.StopAsync();

        await Assert.That(timeProvider.GetDelays()).StartsWith($"{Longest}");
    }

    /// <summary>An endless delay before a repeated publication does not become a busy loop.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LongPublishRetryDelay_IsWaitedForAsync()
    {
        var timeProvider = new RecordingTimeProvider();
        using var transport = new ScriptedMqttClient();
        transport.PublishHandler = (_, _) => transport.PublishedMessages.Count == 1
            ? Task.FromException<MqttClientPublishResult>(Outage)
            : Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success));
        using var client = Support.CreateClient(transport);

        await client.StartAsync(Support.CreateOptions(options =>
        {
            options.TimeProvider = timeProvider;
            options.PublishRetryDelay = TimeSpan.MaxValue;
        }));
        await client.EnqueueAsync(Support.CreateMessage(Topic));
        await Support.WaitUntilAsync(() => client.PendingApplicationMessagesCount == 0);
        await client.StopAsync();

        await Assert.That(timeProvider.GetDelays()).IsEqualTo($"{Longest}");
    }

    /// <summary>A client without an effective operation timeout still connects.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LongTimeout_AllowsConnectionsAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);

        await client.StartAsync(Support.CreateOptions(static options => options.ClientOptions!.Timeout = TimeSpan.MaxValue));
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.StopAsync();

        await Assert.That(transport.DisconnectCount).IsEqualTo(1);
    }

    /// <summary>The builder refuses negative delays.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Builder_RefusesNegativeDelaysAsync()
    {
        await Assert.That(static () => new ResilientMqttClientOptionsBuilder().WithAutoReconnectDelay(-Supported)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(static () => new ResilientMqttClientOptionsBuilder().WithConnectionCheckInterval(-Supported)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(static () => new ResilientMqttClientOptionsBuilder().WithPublishRetryDelay(-Supported)).Throws<ArgumentOutOfRangeException>();
    }
}
