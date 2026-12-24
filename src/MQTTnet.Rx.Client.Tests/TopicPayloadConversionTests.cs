// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the payload conversions of topic streams.</summary>
public sealed class TopicPayloadConversionTests
{
    /// <summary>The topic of the messages.</summary>
    private const string Topic = "payload/topic";

    /// <summary>The observed dictionary key.</summary>
    private const string Key = "temperature";

    /// <summary>The value of the first device.</summary>
    private const int FirstValue = 1;

    /// <summary>The value of the second device.</summary>
    private const int SecondValue = 99;

    /// <summary>The first number in the payloads.</summary>
    private const int Five = 5;

    /// <summary>The last number in the payloads.</summary>
    private const int Six = 6;

    /// <summary>The number of messages in the dictionary test.</summary>
    private const int MessageCount = 4;

    /// <summary>The values after the first one.</summary>
    private static readonly object?[] ExpectedFirst = [FirstValue];

    /// <summary>The values after the second one.</summary>
    private static readonly object?[] ExpectedSecond = [SecondValue];

    /// <summary>The longest time a test waits for an asynchronous sequence.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>The JSON metadata of the numbers.</summary>
    private static readonly JsonTypeInfo<int> NumberTypeInfo = JsonMetadataServices.CreateValueInfo<int>(JsonSerializerOptions.Default, JsonMetadataServices.Int32Converter);

    /// <summary>Verifies that two sources with the same key do not share values.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ObserveKeepsSourcesApartAsync()
    {
        using var first = new TestSignal<Dictionary<string, object>>();
        using var second = new TestSignal<Dictionary<string, object>>();
        var firstRecorder = new TopicStreamRecorder<object?>();
        var secondRecorder = new TopicStreamRecorder<object?>();
        using var firstSubscription = first.Observe(Key).Subscribe(firstRecorder);
        using var secondSubscription = second.Observe(Key).Subscribe(secondRecorder);

        first.OnNext(new() { [Key] = FirstValue });
        second.OnNext(new() { [Key] = SecondValue });

        await Assert.That(firstRecorder.Values).IsEquivalentTo(ExpectedFirst);
        await Assert.That(secondRecorder.Values).IsEquivalentTo(ExpectedSecond);
    }

    /// <summary>Verifies that a missing dictionary or key is skipped and that a late observer gets the last value.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ObserveSkipsMissingValuesAndReplaysLastOneAsync()
    {
        using var source = new TestSignal<Dictionary<string, object>>();
        var values = source.Observe(Key);
        var recorder = new TopicStreamRecorder<object?>();
        var late = new TopicStreamRecorder<object?>();
        using var subscription = values.Subscribe(recorder);

        source.OnNext(new() { [Key] = FirstValue });
        source.OnNext(null!);
        source.OnNext(new() { ["humidity"] = SecondValue });
        using var lateSubscription = values.Subscribe(late);

        await Assert.That(recorder.Values).IsEquivalentTo(ExpectedFirst);
        await Assert.That(late.Values).IsEquivalentTo(ExpectedFirst);
    }

    /// <summary>Verifies that Observe continues after an error of its source and releases the source with its last observer.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ObserveSurvivesSourceErrorAsync()
    {
        var released = new System.Runtime.CompilerServices.StrongBox<int>();
        var source = new ScriptedObservable<Dictionary<string, object>>((attempt, observer) =>
        {
            if (attempt == 1)
            {
                observer.OnError(new InvalidOperationException("source"));
            }
            else
            {
                observer.OnNext(new() { [Key] = FirstValue });
            }

            return Scope.Create(released, static counter => counter.Value++);
        });
        var recorder = new TopicStreamRecorder<object?>();
        var subscription = source.Observe(Key).Subscribe(recorder);

        var values = await recorder.WaitForCountAsync(1);
        subscription.Dispose();

        await Assert.That(values).IsEquivalentTo(ExpectedFirst);
        await Assert.That(released.Value).IsEqualTo(source.SubscribeCount);
    }

    /// <summary>Verifies that empty and invalid payloads give the default value and do not end the stream.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ToObjectReturnsDefaultForEmptyPayloadAsync()
    {
        int[] expected = [Five, 0, 0, Six];

        await Assert.That(await TestObservableExtensions.ToListAsync(CreateNumbers().ToObject(NumberTypeInfo))).IsEquivalentTo(expected);
        await Assert.That(await TestObservableExtensions.ToListAsync(CreateNumbers().ToObject(ParseNumber))).IsEquivalentTo(expected);
        await Assert.That(await TestObservableBridge.ToSignal(CreateNumbers()).ToObject(NumberTypeInfo).ToObservable().CollectAsync(WaitLimit)).IsEquivalentTo(expected);
        await Assert.That(await TestObservableBridge.ToSignal(CreateNumbers()).ToObject(ParseNumber).ToObservable().CollectAsync(WaitLimit)).IsEquivalentTo(expected);
    }

    /// <summary>Verifies that ToDictionary forwards completion and gives <see langword="null"/> for other payloads.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ToDictionaryForwardsCompletionAsync()
    {
        var result = await TestObservableExtensions.ToListAsync(CreateMessages("{\"a\":1}", string.Empty, "[1]", "{").ToDictionary());

        await Assert.That(result.Count).IsEqualTo(MessageCount);
        await Assert.That(result[0]!["a"]).IsEqualTo(1L);
        result.RemoveAt(0);
        await Assert.That(result).All(static values => values is null);
    }

    /// <summary>Verifies that an exception of the consumer reaches the source and is not turned into another value.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ToDictionaryDoesNotHideConsumerFailureAsync()
    {
        using var messages = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        var calls = 0;
        using var subscription = TestObservableExtensions.Subscribe(messages.ToDictionary(), _ =>
        {
            calls++;
            throw new InvalidOperationException("consumer");
        });

        await Assert.That(() => messages.OnNext(TestDataHelpers.CreateMessageReceivedArgs(Topic, "{\"a\":1}"))).Throws<InvalidOperationException>();
        await Assert.That(calls).IsEqualTo(1);
    }

    /// <summary>Parses a JSON number.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The number.</returns>
    private static int ParseNumber(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetInt32();
    }

    /// <summary>Creates messages with a number, an invalid payload, an empty payload and another number.</summary>
    /// <returns>The messages.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static ScriptedObservable<MqttApplicationMessageReceivedEventArgs> CreateNumbers() => CreateMessages("5", "bad", string.Empty, "6");

    /// <summary>Creates a finite message sequence.</summary>
    /// <param name="payloads">The payloads.</param>
    /// <returns>The messages.</returns>
    private static ScriptedObservable<MqttApplicationMessageReceivedEventArgs> CreateMessages(params string[] payloads) =>
        new((_, observer) =>
        {
            foreach (var payload in payloads)
            {
                observer.OnNext(TestDataHelpers.CreateMessageReceivedArgs(Topic, payload));
            }

            observer.OnCompleted();
            return EmptyDisposable.Instance;
        });
}
