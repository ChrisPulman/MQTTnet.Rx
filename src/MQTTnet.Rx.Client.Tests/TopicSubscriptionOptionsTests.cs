// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the MQTT options that each subscribe overload requests.</summary>
public sealed class TopicSubscriptionOptionsTests
{
    /// <summary>The first topic.</summary>
    private const string FirstTopic = "options/one";

    /// <summary>The second topic.</summary>
    private const string SecondTopic = "options/two";

    /// <summary>The group of the shared subscription.</summary>
    private const string Group = "workers";

    /// <summary>The filter of the shared subscription.</summary>
    private const string SharedTopic = "$share/workers/options/one";

    /// <summary>The subscription identifier of the raw options.</summary>
    private const uint Identifier = 7;

    /// <summary>The longest time a test waits for a request.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>The filters that each overload must request, by overload name.</summary>
    private static readonly Dictionary<string, string[]> Expected = new(StringComparer.Ordinal)
    {
        ["topic and quality of service"] = [$"{FirstTopic} AtLeastOnce False False SendAtSubscribe"],
        ["filter"] = [$"{FirstTopic} ExactlyOnce True True DoNotSendOnSubscribe"],
        ["filter without retry"] = [$"{FirstTopic} ExactlyOnce True True DoNotSendOnSubscribe"],
        ["builder"] = [$"{FirstTopic} AtLeastOnce True False SendAtSubscribe"],
        ["topics with quality of service"] = [$"{FirstTopic} AtLeastOnce False False SendAtSubscribe", $"{SecondTopic} AtLeastOnce False False SendAtSubscribe"],
        ["filters"] = [$"{FirstTopic} ExactlyOnce True True DoNotSendOnSubscribe", $"{SecondTopic} AtLeastOnce False False SendAtSubscribe"],
        ["filters without retry"] = [$"{FirstTopic} ExactlyOnce True True DoNotSendOnSubscribe", $"{SecondTopic} AtLeastOnce False False SendAtSubscribe"],
        ["shared topic"] = [$"{SharedTopic} AtLeastOnce False False SendAtSubscribe"],
    };

    /// <summary>Gets the names of the overloads that every client kind has.</summary>
    public static IEnumerable<string> Overloads => Expected.Keys;

    /// <summary>Verifies the requests of raw client pipelines.</summary>
    /// <param name="overload">The overload name.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MethodDataSource(nameof(Overloads))]
    public async Task RawClientRequestsOptionsAsync(string overload)
    {
        using var client = new ScriptedMqttClient();
        var source = new OpenSource<IMqttClient>(client);
        using var subscription = Subscribe(overload, source).Subscribe();

        await Assert.That(client.SubscribeRequests.ConvertAll(static request => Describe(request.TopicFilters[0]))).IsEquivalentTo(Expected[overload]);
    }

    /// <summary>Verifies the requests of asynchronous raw client pipelines.</summary>
    /// <param name="overload">The overload name.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MethodDataSource(nameof(Overloads))]
    public async Task AsynchronousRawClientRequestsOptionsAsync(string overload)
    {
        using var client = new ScriptedMqttClient();
        var requested = SignalRequests(client, Expected[overload].Length);
        using var subscription = Subscribe(overload, TestObservableBridge.ToSignal(new OpenSource<IMqttClient>(client))).ToObservable().Subscribe();
        await requested.Task.WaitAsync(WaitLimit);

        await Assert.That(client.SubscribeRequests.ConvertAll(static request => Describe(request.TopicFilters[0]))).IsEquivalentTo(Expected[overload]);
    }

    /// <summary>Verifies the requests of resilient client pipelines.</summary>
    /// <param name="overload">The overload name.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MethodDataSource(nameof(Overloads))]
    public async Task ResilientClientRequestsOptionsAsync(string overload)
    {
        using var client = new RecordingResilientClient(Expected[overload].Length);
        using var subscription = Subscribe(overload, new OpenSource<IResilientMqttClient>(client.Client)).Subscribe();

        await Assert.That(client.Filters.ConvertAll(Describe)).IsEquivalentTo(Expected[overload]);
    }

    /// <summary>Verifies the requests of asynchronous resilient client pipelines.</summary>
    /// <param name="overload">The overload name.</param>
    /// <returns>The test task.</returns>
    [Test]
    [MethodDataSource(nameof(Overloads))]
    public async Task AsynchronousResilientClientRequestsOptionsAsync(string overload)
    {
        using var client = new RecordingResilientClient(Expected[overload].Length);
        using var subscription = Subscribe(overload, TestObservableBridge.ToSignal(new OpenSource<IResilientMqttClient>(client.Client))).ToObservable().Subscribe();
        await client.WaitForSubscribeAsync();

        await Assert.That(client.Filters.ConvertAll(Describe)).IsEquivalentTo(Expected[overload]);
    }

    /// <summary>Verifies that subscribe options keep their identifier and user properties for every filter.</summary>
    /// <param name="retryOnError">Whether the overload with a retry policy is used.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task SubscribeOptionsKeepIdentifierAndPropertiesAsync(bool retryOnError)
    {
        using var client = new ScriptedMqttClient();
        using var asynchronousClient = new ScriptedMqttClient();
        var options = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(FirstTopic)
            .WithTopicFilter(SecondTopic)
            .WithSubscriptionIdentifier(Identifier)
            .WithUserProperty("name", "value"u8.ToArray())
            .Build();
        var source = new OpenSource<IMqttClient>(client);
        var asynchronousSource = TestObservableBridge.ToSignal(new OpenSource<IMqttClient>(asynchronousClient));
        var requested = SignalRequests(asynchronousClient, options.TopicFilters.Count);
        using var subscription = (retryOnError ? source.SubscribeToTopics(options) : source.SubscribeToTopics(options, false)).Subscribe();
        using var asynchronousSubscription = (retryOnError ? asynchronousSource.SubscribeToTopics(options) : asynchronousSource.SubscribeToTopics(options, false))
            .ToObservable()
            .Subscribe();
        await requested.Task.WaitAsync(WaitLimit);

        foreach (var requests in new[] { client.SubscribeRequests, asynchronousClient.SubscribeRequests })
        {
            await Assert.That(requests.ConvertAll(static request => request.TopicFilters[0].Topic)).IsEquivalentTo([FirstTopic, SecondTopic]);
            await Assert.That(requests).All(static request => request.SubscriptionIdentifier == Identifier);
            await Assert.That(requests).All(static request => request.UserProperties.Count == 1);
        }
    }

    /// <summary>Verifies that later changes to a filter do not change the pipeline.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FilterIsCopiedAsync()
    {
        using var client = new ScriptedMqttClient();
        var filter = new MqttTopicFilter { Topic = FirstTopic, };
        var stream = new OpenSource<IMqttClient>(client).SubscribeToTopic(filter);

        filter.Topic = SecondTopic;
        using var subscription = stream.Subscribe();

        await Assert.That(client.SubscribeRequests[0].TopicFilters[0].Topic).IsEqualTo(FirstTopic);
    }

    /// <summary>Verifies that invalid filters are refused before a client is used.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task InvalidFiltersAreRefusedAsync()
    {
        using var client = new ScriptedMqttClient();
        var source = new OpenSource<IMqttClient>(client);

        await Assert.That(() => source.SubscribeToTopic(" ")).Throws<ArgumentException>();
        await Assert.That(() => source.SubscribeToTopic(new MqttTopicFilter())).Throws<ArgumentException>();
        await Assert.That(() => source.SubscribeToTopic(new MqttTopicFilter { Topic = SharedTopic, NoLocal = true })).Throws<ArgumentException>();
        await Assert.That(source.SubscribeCount).IsEqualTo(0);
    }

    /// <summary>Verifies that a shared subscription receives the topics of its filter and is removed by its full name.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task SharedSubscriptionDeliversMessagesAsync()
    {
        using var client = new ScriptedMqttClient();
        var recorder = new TopicStreamRecorder<string>();
        var subscription = new OpenSource<IMqttClient>(client)
            .SubscribeToSharedTopic(Group, FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce)
            .ToUtf8String()
            .Subscribe(recorder);

        await client.RaiseApplicationMessageReceivedAsync(TestDataHelpers.CreateMessageReceivedArgs(FirstTopic, Group));
        subscription.Dispose();

        await Assert.That(recorder.Values).IsEquivalentTo([Group]);
        await Assert.That(client.UnsubscribeRequests[0].TopicFilters).IsEquivalentTo([SharedTopic]);
    }

    /// <summary>Calls an overload on a raw client sequence.</summary>
    /// <param name="overload">The overload name.</param>
    /// <param name="source">The clients.</param>
    /// <returns>The messages.</returns>
    private static IObservable<MqttApplicationMessageReceivedEventArgs> Subscribe(string overload, IObservable<IMqttClient> source) =>
        overload switch
        {
            "topic and quality of service" => source.SubscribeToTopic(FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce),
            "filter" => source.SubscribeToTopic(CreateFilter()),
            "filter without retry" => source.SubscribeToTopic(CreateFilter(), false),
            "builder" => source.SubscribeToTopic(Configure),
            "topics with quality of service" => source.SubscribeToTopics(MqttQualityOfServiceLevel.AtLeastOnce, FirstTopic, SecondTopic),
            "filters" => source.SubscribeToTopics([CreateFilter(), CreateSecondFilter()]),
            "filters without retry" => source.SubscribeToTopics([CreateFilter(), CreateSecondFilter()], false),
            _ => source.SubscribeToSharedTopic(Group, FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce),
        };

    /// <summary>Calls an overload on an asynchronous raw client sequence.</summary>
    /// <param name="overload">The overload name.</param>
    /// <param name="source">The clients.</param>
    /// <returns>The messages.</returns>
    private static IObservableAsync<MqttApplicationMessageReceivedEventArgs> Subscribe(string overload, IObservableAsync<IMqttClient> source) =>
        overload switch
        {
            "topic and quality of service" => source.SubscribeToTopic(FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce),
            "filter" => source.SubscribeToTopic(CreateFilter()),
            "filter without retry" => source.SubscribeToTopic(CreateFilter(), false),
            "builder" => source.SubscribeToTopic(Configure),
            "topics with quality of service" => source.SubscribeToTopics(MqttQualityOfServiceLevel.AtLeastOnce, FirstTopic, SecondTopic),
            "filters" => source.SubscribeToTopics([CreateFilter(), CreateSecondFilter()]),
            "filters without retry" => source.SubscribeToTopics([CreateFilter(), CreateSecondFilter()], false),
            _ => source.SubscribeToSharedTopic(Group, FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce),
        };

    /// <summary>Calls an overload on a resilient client sequence.</summary>
    /// <param name="overload">The overload name.</param>
    /// <param name="source">The clients.</param>
    /// <returns>The messages.</returns>
    private static IObservable<MqttApplicationMessageReceivedEventArgs> Subscribe(string overload, IObservable<IResilientMqttClient> source) =>
        overload switch
        {
            "topic and quality of service" => source.SubscribeToTopic(FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce),
            "filter" => source.SubscribeToTopic(CreateFilter()),
            "filter without retry" => source.SubscribeToTopic(CreateFilter(), false),
            "builder" => source.SubscribeToTopic(Configure),
            "topics with quality of service" => source.SubscribeToTopics(MqttQualityOfServiceLevel.AtLeastOnce, FirstTopic, SecondTopic),
            "filters" => source.SubscribeToTopics([CreateFilter(), CreateSecondFilter()]),
            "filters without retry" => source.SubscribeToTopics([CreateFilter(), CreateSecondFilter()], false),
            _ => source.SubscribeToSharedTopic(Group, FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce),
        };

    /// <summary>Calls an overload on an asynchronous resilient client sequence.</summary>
    /// <param name="overload">The overload name.</param>
    /// <param name="source">The clients.</param>
    /// <returns>The messages.</returns>
    private static IObservableAsync<MqttApplicationMessageReceivedEventArgs> Subscribe(string overload, IObservableAsync<IResilientMqttClient> source) =>
        overload switch
        {
            "topic and quality of service" => source.SubscribeToTopic(FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce),
            "filter" => source.SubscribeToTopic(CreateFilter()),
            "filter without retry" => source.SubscribeToTopic(CreateFilter(), false),
            "builder" => source.SubscribeToTopic(Configure),
            "topics with quality of service" => source.SubscribeToTopics(MqttQualityOfServiceLevel.AtLeastOnce, FirstTopic, SecondTopic),
            "filters" => source.SubscribeToTopics([CreateFilter(), CreateSecondFilter()]),
            "filters without retry" => source.SubscribeToTopics([CreateFilter(), CreateSecondFilter()], false),
            _ => source.SubscribeToSharedTopic(Group, FirstTopic, MqttQualityOfServiceLevel.AtLeastOnce),
        };

    /// <summary>Creates a filter with every option set.</summary>
    /// <returns>The filter.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static MqttTopicFilter CreateFilter() =>
        new MqttTopicFilterBuilder()
            .WithTopic(FirstTopic)
            .WithExactlyOnceQoS()
            .WithNoLocal()
            .WithRetainAsPublished()
            .WithRetainHandling(MqttRetainHandling.DoNotSendOnSubscribe)
            .Build();

    /// <summary>Creates a filter for the second topic.</summary>
    /// <returns>The filter.</returns>
    private static MqttTopicFilter CreateSecondFilter() =>
        new() { Topic = SecondTopic, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce, };

    /// <summary>Configures a filter with a builder.</summary>
    /// <param name="builder">The builder.</param>
    private static void Configure(MqttTopicFilterBuilder builder) => _ = builder.WithTopic(FirstTopic).WithAtLeastOnceQoS().WithNoLocal();

    /// <summary>Describes a requested filter.</summary>
    /// <param name="filter">The filter.</param>
    /// <returns>The topic and its options.</returns>
    private static string Describe(MqttTopicFilter filter) =>
        $"{filter.Topic} {filter.QualityOfServiceLevel} {filter.NoLocal} {filter.RetainAsPublished} {filter.RetainHandling}";

    /// <summary>Signals when a client received a number of requests.</summary>
    /// <param name="client">The client.</param>
    /// <param name="count">The number of requests.</param>
    /// <returns>The signal that completes with the last request.</returns>
    private static TaskCompletionSource SignalRequests(ScriptedMqttClient client, int count)
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeHandler = (_, _) =>
        {
            if (client.SubscribeRequests.Count == count)
            {
                requested.SetResult();
            }

            return Task.FromResult(new MqttClientSubscribeResult(0, [], string.Empty, []));
        };
        return requested;
    }
}
