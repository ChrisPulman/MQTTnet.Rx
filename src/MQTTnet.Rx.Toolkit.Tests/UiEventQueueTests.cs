// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies that observed events cannot occupy the UI thread.</summary>
public sealed class UiEventQueueTests
{
    /// <summary>The time that one test event takes.</summary>
    private static readonly TimeSpan SlowEvent = TimeSpan.FromMilliseconds(20);

    /// <summary>The order in which other UI work runs between slow events.</summary>
    private static readonly string[] YieldingOrder = ["first", "input", "second"];

    /// <summary>Checks that events run in order in a single UI callback.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EventsShareOneCallbackAsync()
    {
        const int count = 100;
        var posted = new Queue<Action>();
        var queue = new UiEventQueue(new ManualTimeProvider(), posted.Enqueue, static _ => { });
        List<int> handled = [];
        for (var index = 0; index < count; index++)
        {
            var value = index;
            queue.Enqueue(() => handled.Add(value));
        }

        await Assert.That(posted).Count().IsEqualTo(1);
        posted.Dequeue()();
        await Assert.That(handled).IsEquivalentTo(Enumerable.Range(0, count));
        await Assert.That(posted).IsEmpty();
    }

    /// <summary>Checks that slow events let other UI work run between them.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SlowEventsYieldToOtherWorkAsync()
    {
        var clock = new ManualTimeProvider();
        var posted = new Queue<Action>();
        var queue = new UiEventQueue(clock, posted.Enqueue, static _ => { });
        List<string> order = [];
        queue.Enqueue(() => Handle("first"));
        queue.Enqueue(() => Handle("second"));
        queue.Post(() => order.Add("input"));
        while (posted.TryDequeue(out var action))
        {
            action();
        }

        await Assert.That(order).IsEquivalentTo(YieldingOrder);

        void Handle(string name)
        {
            order.Add(name);
            clock.Advance(SlowEvent);
        }
    }

    /// <summary>Checks that excess events are dropped and counted, and that events queued by the report still run.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ExcessEventsAreDroppedAndCountedAsync()
    {
        const int excess = 7;
        var posted = new Queue<Action>();
        var handled = 0;
        var dropped = 0L;
        UiEventQueue? queue = null;
        queue = new(new ManualTimeProvider(), posted.Enqueue, count =>
        {
            dropped += count;
            queue!.Enqueue(() => handled++);
        });
        for (var index = 0; index < UiEventQueue.Capacity + excess; index++)
        {
            queue.EnqueueOrDrop(() => handled++);
        }

        while (posted.TryDequeue(out var action))
        {
            action();
        }

        await Assert.That(dropped).IsEqualTo(excess);
        await Assert.That(handled).IsEqualTo(UiEventQueue.Capacity + 1);
    }
}
