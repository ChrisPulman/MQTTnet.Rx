// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies topic matching, shared subscription filters and subscription results.</summary>
public sealed class TopicMatchingTests
{
    /// <summary>The group used for shared subscriptions.</summary>
    private const string Group = "workers";

    /// <summary>The topic filter used for shared subscriptions.</summary>
    private const string Filter = "jobs/+";

    /// <summary>The text of an exception.</summary>
    private const string Text = "exception text";

    /// <summary>The shared subscription of the group and topic filter.</summary>
    private const string SharedFilter = "$share/workers/jobs/+";

    /// <summary>Verifies the MQTT matching rules.</summary>
    /// <param name="topic">The received topic.</param>
    /// <param name="filter">The subscription filter.</param>
    /// <param name="expected">Whether the topic matches.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("a/b", "a/b", true)]
    [Arguments("a/b", "a/c", false)]
    [Arguments("a", "a/#", true)]
    [Arguments("a/b/c", "a/#", true)]
    [Arguments("sport/tennis", "sport/+/#", true)]
    [Arguments("sport/tennis/player", "sport/+/#", true)]
    [Arguments("sport", "sport/+/#", false)]
    [Arguments("news/tennis", "sport/+/#", false)]
    [Arguments("$SYS/broker", "#", false)]
    [Arguments("$SYS/broker", "+/#", false)]
    [Arguments("$SYS/broker", "$SYS/#", true)]
    [Arguments("jobs/1", "$share/workers/jobs/+", true)]
    [Arguments("jobs/1/done", "$share/workers/jobs/+", false)]
    [Arguments("jobs", "$share/workers/+/#", true)]
    [Arguments("jobs/1", "$share/workers", false)]
    public async Task IsMatchFollowsMqttRulesAsync(string topic, string filter, bool expected) =>
        await Assert.That(TopicMatching.IsMatch(topic, filter)).IsEqualTo(expected);

    /// <summary>Verifies that every topic-filter operator understands shared subscriptions and parent topics.</summary>
    /// <param name="filter">The subscription filter.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("$share/workers/jobs/+")]
    [Arguments("jobs/+/#")]
    public async Task FilterOperatorsUseMqttRulesAsync(string filter)
    {
        var message = TestDataHelpers.CreateMessageReceivedArgs("jobs/1", "payload");
        var source = TestObservableBridge.ToSignal(SignalOf(message));

        await Assert.That(await TestObservableExtensions.ToListAsync(SignalOf(message).WhereTopicIsMatch(filter))).Count().IsEqualTo(1);
        await Assert.That(await TestObservableExtensions.ToListAsync(SignalOf(message).WhereTopicMatchesAny("other", filter))).Count().IsEqualTo(1);
        await Assert.That(await TestObservableExtensions.ToListAsync(SignalOf(message).WhereTopicIsNotMatch(filter))).IsEmpty();
        await Assert.That(await source.WhereTopicMatchesAny("other", filter).ToObservable().CollectAsync()).Count().IsEqualTo(1);
        await Assert.That(await source.WhereTopicMatchesAny(filter).ToObservable().CollectAsync()).Count().IsEqualTo(1);
        await Assert.That(await source.WhereTopicIsNotMatch(filter).ToObservable().CollectAsync()).IsEmpty();
    }

    /// <summary>Verifies that a shared subscription filter can be built and read.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SharedSubscriptionRoundTripsAsync()
    {
        var filter = MqttSharedSubscription.Create(Group, Filter);
        var isShared = MqttSharedSubscription.TryParse(filter, out var group, out var topicFilter);

        await Assert.That(filter).IsEqualTo(SharedFilter);
        await Assert.That(isShared).IsTrue();
        await Assert.That(group).IsEqualTo(Group);
        await Assert.That(topicFilter).IsEqualTo(Filter);
    }

    /// <summary>Verifies that invalid group names and filters are refused.</summary>
    /// <param name="group">The group name.</param>
    /// <param name="topicFilter">The topic filter.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("", "jobs/+")]
    [Arguments("a/b", "jobs/+")]
    [Arguments("a+", "jobs/+")]
    [Arguments("#", "jobs/+")]
    [Arguments("workers", " ")]
    public async Task SharedSubscriptionRejectsInvalidPartsAsync(string group, string topicFilter) =>
        await Assert.That(() => MqttSharedSubscription.Create(group, topicFilter)).Throws<ArgumentException>();

    /// <summary>Verifies that other filters are returned unchanged.</summary>
    /// <param name="filter">The subscription filter.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("jobs/+")]
    [Arguments("$share/workers")]
    [Arguments("$share//jobs")]
    [Arguments("$share/workers/")]
    [Arguments("$share/a+/jobs")]
    public async Task TryParseReturnsOtherFiltersUnchangedAsync(string filter)
    {
        var isShared = MqttSharedSubscription.TryParse(filter, out var group, out var topicFilter);

        await Assert.That(isShared).IsFalse();
        await Assert.That(group).IsEmpty();
        await Assert.That(topicFilter).IsEqualTo(filter);
    }

    /// <summary>Verifies the outcome properties of subscribe results.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SubscribeResultReportsRefusedFiltersAsync()
    {
        var granted = new MqttClientSubscribeResultItem(new() { Topic = Filter }, MqttClientSubscribeResultCode.GrantedQoS2);
        var refused = new MqttClientSubscribeResultItem(new() { Topic = Group }, MqttClientSubscribeResultCode.NotAuthorized);
        var success = new MqttClientSubscribeResult(0, [granted], string.Empty, []);
        var failure = new MqttClientSubscribeResult(0, [granted, refused], string.Empty, []);

        await Assert.That(success.IsSuccess).IsTrue();
        await Assert.That(failure.IsSuccess).IsFalse();
        await Assert.That(failure.FailedItems).IsEquivalentTo([refused]);
    }

    /// <summary>Verifies the outcome properties of unsubscribe results.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task UnsubscribeResultReportsRefusedFiltersAsync()
    {
        var removed = new MqttClientUnsubscribeResultItem(Filter, MqttClientUnsubscribeResultCode.NoSubscriptionExisted);
        var refused = new MqttClientUnsubscribeResultItem(Group, MqttClientUnsubscribeResultCode.NotAuthorized);
        var success = new MqttClientUnsubscribeResult(0, [removed], string.Empty, []);
        var failure = new MqttClientUnsubscribeResult(0, [removed, refused], string.Empty, []);

        await Assert.That(success.IsSuccess).IsTrue();
        await Assert.That(failure.IsSuccess).IsFalse();
        await Assert.That(failure.FailedItems).IsEquivalentTo([refused]);
    }

    /// <summary>Verifies the messages and properties of the rejection exception.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectionExceptionDescribesRefusedFiltersAsync()
    {
        var granted = new MqttClientSubscribeResultItem(new() { Topic = Filter }, MqttClientSubscribeResultCode.GrantedQoS1);
        var refused = new MqttClientSubscribeResultItem(new() { Topic = "secret" }, MqttClientSubscribeResultCode.NotAuthorized);
        var result = new MqttClientSubscribeResult(0, [granted, refused], string.Empty, []);
        var explained = new MqttClientSubscribeResult(0, [refused], "Ask the administrator.", []);
        var cause = new InvalidOperationException("cause");

        var fromResult = new MqttSubscriptionRejectedException(result);

        await Assert.That(fromResult.Message).IsEqualTo("The broker refused the subscription to 'secret': NotAuthorized.");
        await Assert.That(fromResult.SubscribeResult).IsSameReferenceAs(result);
        await Assert.That(new MqttSubscriptionRejectedException(explained).Message).EndsWith("NotAuthorized. Ask the administrator.");
        await Assert.That(new MqttSubscriptionRejectedException().SubscribeResult).IsNull();
        await Assert.That(new MqttSubscriptionRejectedException(Text).Message).IsEqualTo(Text);
        await Assert.That(new MqttSubscriptionRejectedException(Text, cause).InnerException).IsSameReferenceAs(cause);
        await Assert.That(static () => new MqttSubscriptionRejectedException((MqttClientSubscribeResult)null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Creates a sequence with one message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The sequence.</returns>
    private static ScriptedObservable<MqttApplicationMessageReceivedEventArgs> SignalOf(MqttApplicationMessageReceivedEventArgs message) =>
        new((_, observer) =>
        {
            observer.OnNext(message);
            observer.OnCompleted();
            return ReactiveUI.Primitives.Disposables.EmptyDisposable.Instance;
        });
}
