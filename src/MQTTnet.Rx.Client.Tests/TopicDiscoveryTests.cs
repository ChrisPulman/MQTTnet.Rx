// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;
using MQTTnet.Rx.Client.Tests.Helpers;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies topic discovery with a controlled clock.</summary>
public sealed class TopicDiscoveryTests
{
    /// <summary>The first topic.</summary>
    private const string FirstTopic = "discovery/one";

    /// <summary>The second topic.</summary>
    private const string SecondTopic = "discovery/two";

    /// <summary>The number of snapshots or topics after two topics.</summary>
    private const int Two = 2;

    /// <summary>The number of snapshots after one cleanup.</summary>
    private const int Three = 3;

    /// <summary>The filter that matches every ordinary topic.</summary>
    private const string EveryTopic = "#";

    /// <summary>The filter that matches the broker status topics.</summary>
    private const string StatusTopics = "$SYS/#";

    /// <summary>The time after which a silent topic is removed.</summary>
    private static readonly TimeSpan Expiry = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that every notification is an independent copy and that silent topics are removed.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SnapshotsStayUnchangedAndExpireAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        var recorder = new TopicStreamRecorder<IEnumerable<(string Topic, DateTime LastSeen)>>();
        var subscription = new OpenSource<IMqttClient>(client).DiscoverTopics(Expiry, time).Subscribe(recorder);

        await SendAsync(client, FirstTopic);
        await SendAsync(client, SecondTopic);
        time.Advance(Expiry / Two);
        await SendAsync(client, SecondTopic);
        time.Advance((Expiry / Two) + TimeSpan.FromTicks(1));
        subscription.Dispose();
        var snapshots = Array.ConvertAll(recorder.Values, Describe);

        await Assert.That(snapshots.Length).IsEqualTo(Three);
        await Assert.That(snapshots[0]).IsEqualTo(FirstTopic);
        await Assert.That(snapshots[1]).IsEqualTo($"{FirstTopic} {SecondTopic}");
        await Assert.That(snapshots[Two]).IsEqualTo(SecondTopic);
        await Assert.That(time.ActiveTimerCount).IsEqualTo(0);
    }

    /// <summary>Verifies that the filters of the caller are used by every client kind.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task CustomFiltersIncludeStatusTopicsAsync()
    {
        using var client = new ScriptedMqttClient();
        using var resilient = new RecordingResilientClient(1);
        string[] filters = [EveryTopic, StatusTopics];
        var recorder = new TopicStreamRecorder<IEnumerable<(string Topic, DateTime LastSeen)>>();
        using var raw = new OpenSource<IMqttClient>(client).DiscoverTopics(filters, null, TimeProvider.System).Subscribe(recorder);
        using var resilientSubscription = new OpenSource<IResilientMqttClient>(resilient.Client).DiscoverTopics(filters, null, TimeProvider.System).Subscribe();

        await SendAsync(client, "$SYS/broker/uptime");

        await Assert.That(client.SubscribeRequests.ConvertAll(static request => request.TopicFilters[0].Topic)).IsEquivalentTo(filters);
        await Assert.That(resilient.Filters.ConvertAll(static filter => filter.Topic)).IsEquivalentTo(filters);
        await Assert.That(recorder.Values).Count().IsEqualTo(1);
    }

    /// <summary>Verifies that the asynchronous form uses the filters of the caller.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task AsynchronousDiscoveryUsesCustomFiltersAsync()
    {
        using var client = new ScriptedMqttClient();
        using var resilient = new RecordingResilientClient(1);
        string[] filters = [StatusTopics];
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = (_, _) =>
        {
            requested.SetResult();
            return Task.FromResult(new MqttClientSubscribeResult(0, [], string.Empty, []));
        };
        using var raw = TestObservableBridge.ToSignal(new OpenSource<IMqttClient>(client))
            .DiscoverTopics(filters, Expiry, TimeProvider.System)
            .ToObservable()
            .Subscribe();
        using var resilientSubscription = TestObservableBridge.ToSignal(new OpenSource<IResilientMqttClient>(resilient.Client))
            .DiscoverTopics(filters, Expiry, TimeProvider.System)
            .ToObservable()
            .Subscribe();

        await requested.Task.WaitAsync(Expiry);
        await resilient.WaitForSubscribeAsync();

        await Assert.That(client.SubscribeRequests[0].TopicFilters[0].Topic).IsEqualTo(StatusTopics);
        await Assert.That(resilient.Filters[0].Topic).IsEqualTo(StatusTopics);
    }

    /// <summary>Verifies that discovery forwards the end of its messages and stops its timer.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DiscoveryForwardsTerminalNotificationsAsync()
    {
        using var client = new ScriptedMqttClient();
        var time = new SubscriptionTestTimeProvider();
        using var clients = new TestSignal<IMqttClient>();
        var completed = new TopicStreamRecorder<IEnumerable<(string Topic, DateTime LastSeen)>>();
        var failed = new TopicStreamRecorder<IEnumerable<(string Topic, DateTime LastSeen)>>();
        using var completedSubscription = clients.DiscoverTopics(TimeSpan.FromHours(1), time).Subscribe(completed);
        await time.WaitForTimerAsync(TimeSpan.FromMinutes(1));
        using var conflicting = new OpenSource<IMqttClient>(client).SubscribeToTopic(new MqttTopicFilter { Topic = EveryTopic, NoLocal = true }).Subscribe();
        using var failedSubscription = new OpenSource<IMqttClient>(client).DiscoverTopics(Expiry, time).Subscribe(failed);

        clients.OnCompleted();

        await completed.WaitForCompletionAsync();
        await Assert.That(await failed.WaitForErrorAsync()).IsTypeOf<InvalidOperationException>();
        await Assert.That(time.ActiveTimerCount).IsEqualTo(0);
    }

    /// <summary>Joins the topics of a notification.</summary>
    /// <param name="topics">The active topics.</param>
    /// <returns>The topics.</returns>
    private static string Describe(IEnumerable<(string Topic, DateTime LastSeen)> topics)
    {
        List<string> names = [];
        foreach (var (topic, _) in topics)
        {
            names.Add(topic);
        }

        return string.Join(' ', names);
    }

    /// <summary>Delivers a message to the client.</summary>
    /// <param name="client">The client.</param>
    /// <param name="topic">The topic.</param>
    /// <returns>A task that completes with the delivery.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static Task SendAsync(ScriptedMqttClient client, string topic) =>
        client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(topic, "payload"));
}
