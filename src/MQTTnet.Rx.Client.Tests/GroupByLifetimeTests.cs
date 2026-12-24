// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
using MQTTnet.Rx.Client.Reactive.MemoryEfficient;
#else
using MQTTnet.Rx.Client.MemoryEfficient;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the lifetime of the groups of a grouped sequence.</summary>
public sealed class GroupByLifetimeTests
{
    /// <summary>The topic of the first group.</summary>
    private const string FirstTopic = "group/first";

    /// <summary>The topic of the second group.</summary>
    private const string SecondTopic = "group/second";

    /// <summary>The number of sequences that end with an error.</summary>
    private const int ExpectedErrors = 2;

    /// <summary>Verifies that a group continues after the subscription to the groups ended.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GroupOutlivesTheOuterSubscriptionAsync()
    {
        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        List<string> topics = [];
        var isCompleted = false;
        var subscription = LowAllocExtensions.GroupByTopic(source).Take(1).SelectMany(static group => group)
            .Subscribe(message => topics.Add(message.ApplicationMessage.Topic), static _ => { }, () => isCompleted = true);

        Send(source, FirstTopic, SecondTopic, FirstTopic);

        await Assert.That(topics).IsEquivalentTo([FirstTopic, FirstTopic]);
        await Assert.That(source.IsObserved).IsTrue();
        source.OnCompleted();
        await Assert.That(isCompleted).IsTrue();
        subscription.Dispose();
    }

    /// <summary>Verifies that the source is released with the last subscription.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SourceIsReleasedWithTheLastSubscriptionAsync()
    {
        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        IObservable<MqttApplicationMessageReceivedEventArgs>? group = null;
        List<string> topics = [];
        var outer = LowAllocExtensions.GroupByTopic(source).Subscribe(value => group = value);
        Send(source, FirstTopic);
        var inner = group!.Subscribe(message => topics.Add(message.ApplicationMessage.Topic));

        outer.Dispose();
        Send(source, FirstTopic);
        await Assert.That(source.IsObserved).IsTrue();
        inner.Dispose();
        inner.Dispose();
        await Assert.That(source.IsObserved).IsFalse();
        group!.Subscribe(message => topics.Add(message.ApplicationMessage.Topic)).Dispose();

        await Assert.That(topics).IsEquivalentTo([FirstTopic]);
    }

    /// <summary>Verifies that an error of the source ends the groups after the outer subscription.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SourceErrorEndsRemainingGroupsAsync()
    {
        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        List<Exception> errors = [];
        var failure = new InvalidOperationException("failed");
        using var remaining = LowAllocExtensions.GroupByTopic(source).Take(1).SelectMany(static group => group)
            .Subscribe(static _ => { }, errors.Add, static () => { });
        using var complete = LowAllocExtensions.GroupByTopic(source).Subscribe(static _ => { }, errors.Add, static () => { });
        Send(source, FirstTopic);

        source.OnError(failure);

        await Assert.That(errors).Count().IsEqualTo(ExpectedErrors);
    }

    /// <summary>Sends one message to each topic.</summary>
    /// <param name="source">The source.</param>
    /// <param name="topics">The topics.</param>
    private static void Send(TestSignal<MqttApplicationMessageReceivedEventArgs> source, params ReadOnlySpan<string> topics)
    {
        foreach (var topic in topics)
        {
            source.OnNext(TestDataHelpers.CreateMessageReceivedArgs(topic, "payload"));
        }
    }
}
