// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies operators whose client sequence emits a client again after each connection.</summary>
public sealed class RepeatedClientTests
{
    /// <summary>The number of times the sequence emits the client.</summary>
    private const int Emissions = 5;

    /// <summary>The number of pings to wait for.</summary>
    private const int Pings = 3;

    /// <summary>The number of the attempt that follows several delays.</summary>
    private const int DelayedAttempt = 5;

    /// <summary>The time between two pings in milliseconds.</summary>
    private const int PingIntervalMilliseconds = 100;

    /// <summary>The shortest time in which one interval can send the pings, in milliseconds.</summary>
    private const int ShortestTimeMilliseconds = 250;

    /// <summary>The longest time to wait for a notification.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that one interval sends the pings of a client that is emitted several times.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PingPeriodicallyUsesOneIntervalForEachClientAsync(bool asynchronous)
    {
        using var client = new ScriptedMqttClient();
        using var clients = new TestSignal<IMqttClient>();
        var interval = TimeSpan.FromMilliseconds(PingIntervalMilliseconds);
        var completed = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pings = 0;
        var start = Stopwatch.GetTimestamp();
        using var subscription = (asynchronous
            ? clients.ToAsyncSource().PingPeriodically(interval).ToObservable()
            : clients.PingPeriodically(interval)).Subscribe(_ =>
        {
            if (Interlocked.Increment(ref pings) == Pings)
            {
                completed.SetResult(Stopwatch.GetElapsedTime(start));
            }
        });

        for (var emission = 0; emission < Emissions; emission++)
        {
            clients.OnNext(client);
        }

        var elapsed = await completed.Task.WaitAsync(OperationTimeout);
        await Assert.That(elapsed).IsGreaterThan(TimeSpan.FromMilliseconds(ShortestTimeMilliseconds));
    }

    /// <summary>Verifies that the connection status attaches one handler to a client that is emitted several times.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ConnectionStatusAttachesOnceToEachClientAsync()
    {
        using var client = new ScriptedMqttClient();
        using var other = new ScriptedMqttClient();
        using var clients = new TestSignal<IMqttClient>();
        using var subscription = clients.ConnectionStatus().Subscribe(static _ => { });

        for (var emission = 0; emission < Emissions; emission++)
        {
            clients.OnNext(client);
            clients.OnNext(other);
        }

        await Assert.That(client.GetDisconnectedHandlerCount()).IsEqualTo(1);
        await Assert.That(other.GetDisconnectedHandlerCount()).IsEqualTo(1);
    }

    /// <summary>Verifies that a client sequence which always fails is not subscribed again without a delay.</summary>
    /// <param name="isPing">Whether to ping the clients instead of waiting for their connection.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task FailingAsyncClientsAreRetriedWithDelaysAsync(bool isPing)
    {
        var attempts = 0;
        var delayed = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
        var start = Stopwatch.GetTimestamp();
        using var subscription = isPing
            ? Signal.Defer(Fail<IMqttClient>).ToAsyncSource().PingPeriodically(OperationTimeout).ToObservable().Subscribe(static _ => { })
            : Signal.Defer(Fail<IResilientMqttClient>).ToAsyncSource().WhenReady().ToObservable().Subscribe(static _ => { });

        var elapsed = await delayed.Task.WaitAsync(OperationTimeout);

        await Assert.That(elapsed).IsGreaterThan(TimeSpan.FromMilliseconds(ShortestTimeMilliseconds));

        IObservable<T> Fail<T>()
        {
            if (Interlocked.Increment(ref attempts) == DelayedAttempt)
            {
                _ = delayed.TrySetResult(Stopwatch.GetElapsedTime(start));
            }

            return Signal.Fail<T>(new InvalidOperationException("The source failed."));
        }
    }
}
