// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that asynchronous sequences release their source, so that a client leaves the broker.</summary>
public sealed class AsynchronousReleaseTests
{
    /// <summary>The longest time to wait for the release.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>A raw client is released although the subscription token is canceled before the disposal.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ConnectedClient_IsReleasedAfterACanceledTokenAsync()
    {
        using var client = Substitute.For<IMqttClient>();
        _ = client.IsConnected.Returns(true);

        await VerifyReleaseAfterCancellationAsync(
            client,
            static clients => clients.WithClientOptions(static options => options.WithTcpServer("127.0.0.1")));
    }

    /// <summary>A resilient client is released although the subscription token is canceled before the disposal.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StartedClient_IsReleasedAfterACanceledTokenAsync()
    {
        using var client = Substitute.For<IResilientMqttClient>();
        _ = client.IsStarted.Returns(true);

        await VerifyReleaseAfterCancellationAsync(client, static clients => clients.WithResilientClientOptions(static _ => { }));
    }

    /// <summary>A client that is still starting when its subscriber leaves is released.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task StartingClient_IsReleasedWhenTheSubscriberLeavesAsync()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var client = Substitute.For<IResilientMqttClient>();
        _ = client.StartAsync(Arg.Any<ResilientMqttClientOptions>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            _ = started.TrySetResult();
            return Task.Delay(Timeout.InfiniteTimeSpan, call.Arg<CancellationToken>());
        });

        var subscription = CreateSource(client, released)
            .WithResilientClientOptions(static options => options.WithClientOptions(static clientOptions => clientOptions.WithTcpServer("127.0.0.1")))
            .ToObservable()
            .Subscribe(new SignalRecorder<IResilientMqttClient>());
        await started.Task.WaitAsync(OperationTimeout);
        subscription.Dispose();

        await Assert.That(await released.Task.WaitAsync(OperationTimeout)).IsTrue();
    }

    /// <summary>The bridge to a synchronous sequence releases a source behind operators that keep it after a cancellation.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Bridge_ReleasesTheSourceOfAsynchronousOperatorsAsync()
    {
        var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var recorder = new SignalRecorder<int>();

        var subscription = CreateSource(1, released).Select(static value => value + 1).ToObservable().Subscribe(recorder);
        subscription.Dispose();

        await Assert.That(await released.Task.WaitAsync(OperationTimeout)).IsTrue();
    }

    /// <summary>Cancels the token of a subscription, disposes it and waits for the release of the source.</summary>
    /// <typeparam name="T">The client type.</typeparam>
    /// <param name="client">The client.</param>
    /// <param name="prepare">Adds the step that prepares the client.</param>
    /// <returns>The test task.</returns>
    private static async Task VerifyReleaseAfterCancellationAsync<T>(T client, Func<IObservableAsync<T>, IObservableAsync<T>> prepare)
    {
        var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var observer = new RecordingObserverAsync<T>();
        using var cancellation = new CancellationTokenSource();

        var subscription = await prepare(CreateSource(client, released)).SubscribeAsync(observer, cancellation.Token);
        await cancellation.CancelAsync();
        await subscription.DisposeAsync();

        await Assert.That(await released.Task.WaitAsync(OperationTimeout)).IsTrue();
        await Assert.That(observer.Values).IsEquivalentTo([client]);
    }

    /// <summary>Creates a sequence that emits one value and reports its release.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="released">Completes when the subscription is disposed.</param>
    /// <returns>The sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservableAsync<T> CreateSource<T>(T value, TaskCompletionSource<bool> released) =>
        SignalAsync.Create<T>(async (observer, cancellationToken) =>
        {
            await observer.OnNextAsync(value, cancellationToken);
            return new RecordingAsyncDisposable(released);
        });
}
