// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
#if REACTIVE_SHIM
using MQTTnet.Rx.Client.Reactive.MemoryEfficient;
#else
using MQTTnet.Rx.Client.MemoryEfficient;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
using MessageChannel = System.Threading.Channels.Channel;
using PrimitivesResult = ReactiveUI.Primitives.Result;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that slow and failing observers limit the messages that wait.</summary>
public sealed class BackPressureTests
{
    /// <summary>The number of messages sent.</summary>
    private const int MessageCount = 6;

    /// <summary>The number of messages that may wait.</summary>
    private const int QueueCapacity = 2;

    /// <summary>The longest time to wait for a message.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Verifies that messages are dropped while an asynchronous observer is busy.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task BusyAsyncObserverDropsMessagesAsync()
    {
        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        List<string> dropped = [];
        var observer = new GatedObserver();
        await using var subscription = await source.ToAsyncSource()
            .WithBackPressureDrop(message => dropped.Add(message.ApplicationMessage.Topic))
            .SubscribeAsync(observer.OnNextAsync, null, observer.OnCompletedAsync);

        Send(source);
        observer.Release(1);
        await Assert.That(await observer.ReadAsync()).IsEqualTo("0");
        await Assert.That(dropped).IsEquivalentTo(["1", "2", "3", "4", "5"]);
        source.OnCompleted();
        _ = await observer.Completion.WaitAsync(OperationTimeout);
    }

    /// <summary>Verifies that messages above the capacity are reported and the others are delivered before the end.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task BusyAsyncObserverQueuesUpToTheCapacityAsync()
    {
        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        List<string> overflow = [];
        var observer = new GatedObserver();
        await using var subscription = await source.ToAsyncSource()
            .WithBackPressureQueue(QueueCapacity, message => overflow.Add(message.ApplicationMessage.Topic))
            .SubscribeAsync(observer.OnNextAsync, null, observer.OnCompletedAsync);

        Send(source);
        source.OnCompleted();
        observer.Release(QueueCapacity + 1);
        List<string> delivered = [await observer.ReadAsync(), await observer.ReadAsync(), await observer.ReadAsync()];
        _ = await observer.Completion.WaitAsync(OperationTimeout);

        await Assert.That(delivered).IsEquivalentTo(["0", "1", "2"]);
        await Assert.That(overflow).IsEquivalentTo(["3", "4", "5"]);
    }

    /// <summary>Verifies that messages above the capacity are discarded without a callback.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task AsyncOverflowNeedsNoCallbackAsync()
    {
        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        var observer = new GatedObserver();
        await using var subscription = await source.ToAsyncSource().WithBackPressureQueue(1)
            .SubscribeAsync(observer.OnNextAsync, null, observer.OnCompletedAsync);

        Send(source);
        source.OnCompleted();
        observer.Release(QueueCapacity);
        List<string> delivered = [await observer.ReadAsync(), await observer.ReadAsync()];
        _ = await observer.Completion.WaitAsync(OperationTimeout);

        await Assert.That(delivered).IsEquivalentTo(["0", "1"]);
    }

    /// <summary>Verifies that an exception of an observer does not stop the queue.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task QueueContinuesAfterAnObserverExceptionAsync()
    {
        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        List<string> delivered = [];
        List<string> overflow = [];
        using var subscription = source
            .WithBackPressureQueue(QueueCapacity, message => overflow.Add(message.ApplicationMessage.Topic))
            .Subscribe(message =>
            {
                delivered.Add(message.ApplicationMessage.Topic);
                if (delivered.Count == 1)
                {
                    throw new InvalidOperationException("The observer failed.");
                }
            });

        await Assert.That(() => source.OnNext(TestDataHelpers.CreateMessageReceivedArgs("0", "0"))).Throws<InvalidOperationException>();
        for (var index = 1; index < MessageCount; index++)
        {
            source.OnNext(TestDataHelpers.CreateMessageReceivedArgs($"{index}", "0"));
        }

        await Assert.That(delivered).IsEquivalentTo(["0", "1", "2", "3", "4", "5"]);
        await Assert.That(overflow).IsEmpty();
    }

    /// <summary>Verifies that an exception of an observer on the task pool ends the sequence with an error.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task TaskPoolReportsAnObserverExceptionAsync()
    {
        using var source = new TestSignal<MqttApplicationMessageReceivedEventArgs>();
        var failure = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var delivered = 0;
        using var subscription = source.ObserveOnThreadPool().Subscribe(
            _ =>
            {
                delivered++;
                throw new InvalidOperationException("The observer failed.");
            },
            failure.SetResult,
            static () => { });

        Send(source);

        await Assert.That(await failure.Task.WaitAsync(OperationTimeout)).IsTypeOf<InvalidOperationException>();
        await Assert.That(delivered).IsEqualTo(1);
        await Assert.That(source.IsObserved).IsFalse();
    }

    /// <summary>Sends messages whose topics count from zero.</summary>
    /// <param name="source">The source.</param>
    private static void Send(TestSignal<MqttApplicationMessageReceivedEventArgs> source)
    {
        for (var index = 0; index < MessageCount; index++)
        {
            source.OnNext(TestDataHelpers.CreateMessageReceivedArgs($"{index}", "0"));
        }
    }

    /// <summary>Handles a message only after the test released it.</summary>
    private sealed class GatedObserver
    {
        /// <summary>Holds one item for each message that may be handled.</summary>
        private readonly Channel<bool> _permits = MessageChannel.CreateUnbounded<bool>();

        /// <summary>Holds the topics of the handled messages.</summary>
        private readonly Channel<string> _topics = MessageChannel.CreateUnbounded<string>();

        /// <summary>Completes with the sequence.</summary>
        private readonly TaskCompletionSource<PrimitivesResult> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Gets a task that completes with the sequence.</summary>
        public Task<PrimitivesResult> Completion => _completion.Task;

        /// <summary>Handles a message after its release.</summary>
        /// <param name="message">The message.</param>
        /// <param name="cancellationToken">Cancels the wait.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public async ValueTask OnNextAsync(MqttApplicationMessageReceivedEventArgs message, CancellationToken cancellationToken)
        {
            _ = await _permits.Reader.ReadAsync(cancellationToken);
            await _topics.Writer.WriteAsync(message.ApplicationMessage.Topic, cancellationToken);
        }

        /// <summary>Records the end of the sequence.</summary>
        /// <param name="result">The result.</param>
        /// <returns>A completed task.</returns>
        public ValueTask OnCompletedAsync(PrimitivesResult result)
        {
            _completion.SetResult(result);
            return ValueTask.CompletedTask;
        }

        /// <summary>Allows the observer to handle messages.</summary>
        /// <param name="count">The number of messages.</param>
        public void Release(int count)
        {
            for (var index = 0; index < count; index++)
            {
                _ = _permits.Writer.TryWrite(true);
            }
        }

        /// <summary>Reads the topic of the next handled message.</summary>
        /// <returns>The topic.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Task<string> ReadAsync() => _topics.Reader.ReadAsync().AsTask().WaitAsync(OperationTimeout);
    }
}
