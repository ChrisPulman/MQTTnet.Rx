// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Packets;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the packet properties, refusals and retries of resilient subscription requests.</summary>
[NotInParallel]
public sealed class ResilientSubscriptionOptionsTests
{
    /// <summary>The first topic.</summary>
    private const string First = "options/first";

    /// <summary>The second topic.</summary>
    private const string Second = "options/second";

    /// <summary>The third topic.</summary>
    private const string Third = "options/third";

    /// <summary>The first subscription identifier.</summary>
    private const uint FirstIdentifier = 7;

    /// <summary>The second subscription identifier.</summary>
    private const uint SecondIdentifier = 8;

    /// <summary>The number of requests in one session with three different properties.</summary>
    private const int RequestsPerSession = 3;

    /// <summary>Identifiers and user properties are sent, and sent again in a new session.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SubscribeOptions_AreRestoredInANewSessionAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        List<MqttUserProperty> properties = [new("name", "value"u8.ToArray())];
        var identified = new MqttClientSubscribeOptions { TopicFilters = [new() { Topic = First }, new() { Topic = Second }], SubscriptionIdentifier = FirstIdentifier };
        var configured = new MqttClientSubscribeOptions { TopicFilters = [new() { Topic = Third }], SubscriptionIdentifier = FirstIdentifier, UserProperties = properties };

        await client.SubscribeAsync(identified);
        await client.SubscribeAsync(configured);
        await client.SubscribeAsync([new() { Topic = "options/plain" }]);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count == RequestsPerSession);
        transport.SetConnected(false);
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count == RequestsPerSession + RequestsPerSession);
        await client.StopAsync();

        var requests = Array.ConvertAll(transport.SubscribeRequests.ToArray(), DescribeRequest);
        var firstSession = string.Join(';', requests[..RequestsPerSession]);
        await Assert.That(firstSession).IsEqualTo($"{First},{Second}|{FirstIdentifier}|0;{Third}|{FirstIdentifier}|1;options/plain|0|0");
        await Assert.That(string.Join(';', requests[RequestsPerSession..])).IsEqualTo(firstSession);
    }

    /// <summary>A new request for the same topic filter replaces the earlier identifier.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task NewSubscribeOptions_ReplaceTheEarlierOnesAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        await client.SubscribeAsync(new MqttClientSubscribeOptions { TopicFilters = [new() { Topic = First }], SubscriptionIdentifier = FirstIdentifier });
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count == 1);
        await client.SubscribeAsync(new MqttClientSubscribeOptions { TopicFilters = [new() { Topic = First }], SubscriptionIdentifier = SecondIdentifier });
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count == 1 + 1);
        transport.SetConnected(false);
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count == RequestsPerSession);
        await client.StopAsync();

        await Assert.That(string.Join(';', Array.ConvertAll(transport.SubscribeRequests.ToArray(), DescribeRequest)))
            .IsEqualTo($"{First}|{FirstIdentifier}|0;{First}|{SecondIdentifier}|0;{First}|{SecondIdentifier}|0");
    }

    /// <summary>Unsubscribe requests with different user properties use different packets.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task UnsubscribeOptions_KeepTheirUserPropertiesAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var options = new MqttClientUnsubscribeOptions { TopicFilters = [First], UserProperties = [new("name", "value"u8.ToArray())] };

        await client.UnsubscribeAsync(options);
        await client.UnsubscribeAsync([Second]);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => transport.UnsubscribeRequests.Count == 1 + 1);
        await client.StopAsync();

        await Assert.That(transport.UnsubscribeRequests[0].TopicFilters[0]).IsEqualTo(First);
        await Assert.That(transport.UnsubscribeRequests[0].UserProperties).Count().IsEqualTo(1);
        await Assert.That(transport.UnsubscribeRequests[1].TopicFilters[0]).IsEqualTo(Second);
        await Assert.That(transport.UnsubscribeRequests[1].UserProperties).IsNull();
    }

    /// <summary>A topic that the server refuses to unsubscribe is reported.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RefusedUnsubscribe_IsReportedAsync()
    {
        using var transport = new ScriptedMqttClient
        {
            UnsubscribeHandler = static (options, _) => Task.FromResult(new MqttClientUnsubscribeResult(
                1,
                options.TopicFilters.ConvertAll(static topic => new MqttClientUnsubscribeResultItem(
                    topic,
                    topic == First ? MqttClientUnsubscribeResultCode.NotAuthorized : MqttClientUnsubscribeResultCode.NoSubscriptionExisted)),
                string.Empty,
                [])),
        };
        using var client = Support.CreateClient(transport);
        var failures = new ConcurrentQueue<ResilientProcessFailedEventArgs>();
        client.SynchronizingSubscriptionsFailedEvent += (_, args) => failures.Enqueue(args);

        await client.UnsubscribeAsync([First, Second]);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => !failures.IsEmpty);
        await client.StopAsync();

        var failure = failures.ToArray()[0];
        await Assert.That(string.Join(',', failure.RemovedSubscriptions)).IsEqualTo(First);
        await Assert.That(failure.Exception).IsTypeOf<MqttCommunicationException>();
    }

    /// <summary>An unsubscribe request that can never be sent does not affect the others.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task InvalidUnsubscribe_DoesNotAffectOtherTopicsAsync()
    {
        const string invalid = "options/#/first";
        using var transport = new ScriptedMqttClient
        {
            UnsubscribeHandler = static (options, _) => options.TopicFilters.Contains(invalid)
                ? Task.FromException<MqttClientUnsubscribeResult>(new MqttProtocolViolationException("scripted violation"))
                : Task.FromResult(new MqttClientUnsubscribeResult(1, [], string.Empty, [])),
        };
        using var client = Support.CreateClient(transport);
        var failures = new ConcurrentQueue<ResilientProcessFailedEventArgs>();
        client.SynchronizingSubscriptionsFailedEvent += (_, args) => failures.Enqueue(args);

        await client.UnsubscribeAsync([invalid, Second]);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => transport.UnsubscribeRequests.Count == RequestsPerSession && failures.Count == 1);
        await client.StopAsync();

        await Assert.That(transport.UnsubscribeRequests.Count).IsEqualTo(RequestsPerSession);
        await Assert.That(string.Join(',', failures.ToArray()[0].RemovedSubscriptions)).IsEqualTo(invalid);
    }

    /// <summary>A failed request is repeated while the connection stays open.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailedSubscribe_IsRepeatedOnTheSameConnectionAsync()
    {
        using var transport = new ScriptedMqttClient();
        transport.SubscribeHandler = (options, _) => transport.SubscribeRequests.Count == 1
            ? Task.FromException<MqttClientSubscribeResult>(new MqttCommunicationTimedOutException())
            : Task.FromResult(Support.CreateSubscribeResult(options, MqttClientSubscribeResultCode.GrantedQoS1));
        using var client = Support.CreateClient(transport);

        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => client.IsConnected);
        await client.SubscribeAsync([new() { Topic = First }]);
        await Support.WaitUntilAsync(() => transport.SubscribeRequests.Count == 1 + 1);
        await client.StopAsync();

        await Assert.That(transport.ConnectCount).IsEqualTo(1);
        await Assert.That(Support.GetSubscribedTopics(transport)).IsEqualTo($"{First},{First}");
    }

    /// <summary>A canceled request is not stored.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task CanceledRequests_AreNotStoredAsync()
    {
        using var transport = new ScriptedMqttClient();
        using var client = Support.CreateClient(transport);
        var canceled = new CancellationToken(true);

        await Assert.That(async () => await client.SubscribeAsync(new MqttClientSubscribeOptions { TopicFilters = [new() { Topic = First }] }, canceled)).Throws<OperationCanceledException>();
        await Assert.That(async () => await client.UnsubscribeAsync(new MqttClientUnsubscribeOptions { TopicFilters = [First] }, canceled)).Throws<OperationCanceledException>();
        await Assert.That(async () => await client.SubscribeAsync([new() { Topic = First }], canceled)).Throws<OperationCanceledException>();
        await Assert.That(async () => await client.UnsubscribeAsync([First], canceled)).Throws<OperationCanceledException>();
        await client.SubscribeAsync([new() { Topic = Second }], CancellationToken.None);
        await client.UnsubscribeAsync([Third], CancellationToken.None);
        await client.StartAsync(Support.CreateOptions());
        await Support.WaitUntilAsync(() => transport.UnsubscribeRequests.Count == 1);
        await client.StopAsync();

        await Assert.That(Support.GetSubscribedTopics(transport)).IsEqualTo(Second);
        await Assert.That(transport.UnsubscribeRequests[0].TopicFilters[0]).IsEqualTo(Third);
    }

    /// <summary>Messages can be selected by the subscription that they belong to.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task WhereSubscriptionIdentifier_SelectsMatchingMessagesAsync()
    {
        using var transport = new ScriptedMqttClient();
        IMqttClient client = transport;
        List<string> classic = [];
        List<string> asynchronous = [];
        using var classicSubscription = client.ApplicationMessageReceived()
            .WhereSubscriptionIdentifier(FirstIdentifier)
            .Subscribe(args => classic.Add(args.ApplicationMessage.Topic));
        using var asynchronousSubscription = client.ObserveApplicationMessageReceived()
            .WhereSubscriptionIdentifier(SecondIdentifier)
            .ToObservable()
            .Subscribe(args => asynchronous.Add(args.ApplicationMessage.Topic));

        await transport.RaiseApplicationMessageReceivedAsync(CreateReceivedMessage(First, [FirstIdentifier]));
        await transport.RaiseApplicationMessageReceivedAsync(CreateReceivedMessage(Second, [FirstIdentifier, SecondIdentifier]));
        await transport.RaiseApplicationMessageReceivedAsync(CreateReceivedMessage(Third, null));
        await Support.WaitUntilAsync(() => asynchronous.Count == 1);

        await Assert.That(string.Join(',', classic)).IsEqualTo($"{First},{Second}");
        await Assert.That(string.Join(',', asynchronous)).IsEqualTo(Second);
    }

    /// <summary>Describes a request.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The topics, the identifier and the number of user properties.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string DescribeRequest(MqttClientSubscribeOptions request) =>
        $"{string.Join(',', request.TopicFilters.ConvertAll(static filter => filter.Topic))}|{request.SubscriptionIdentifier}|{request.UserProperties?.Count ?? 0}";

    /// <summary>Creates a received message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="identifiers">The subscription identifiers.</param>
    /// <returns>The event arguments.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttApplicationMessageReceivedEventArgs CreateReceivedMessage(string topic, List<uint>? identifiers) =>
        new("scripted-client", new() { Topic = topic, SubscriptionIdentifiers = identifiers }, new() { Topic = topic }, null);
}
