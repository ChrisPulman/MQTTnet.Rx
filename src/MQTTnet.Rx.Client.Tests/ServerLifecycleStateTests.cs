// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the started-state streams of a broker.</summary>
public sealed class ServerLifecycleStateTests
{
    /// <summary>Verifies that an observer can restart the broker while it handles the stopped state.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveIsStartedChanges_AllowsObserverToRestartServerAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        await server.StartAsync();
        var restarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var states = new List<bool>();
        await using var subscription = await server.ObserveIsStartedChanges().SubscribeAsync(
            async (started, cancellationToken) =>
            {
                states.Add(started);
                if (!started)
                {
                    await server.StartAsync();
                }
                else if (states.Count > 1)
                {
                    _ = restarted.TrySetResult();
                }
            },
            CancellationToken.None);

        await server.StopAsync(new()).WaitAsync(ServerTestSupport.Timeout);
        await restarted.Task.WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(states).IsEquivalentTo([true, false, true]);
        await Assert.That(server.IsStarted).IsTrue();
    }

    /// <summary>Verifies that an observer can start the broker while it handles the initial state.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveIsStartedChanges_AllowsObserverToStartServerInitiallyAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        var observed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var subscription = await server.ObserveIsStartedChanges().SubscribeAsync(
                async (started, cancellationToken) =>
                {
                    if (started)
                    {
                        _ = observed.TrySetResult();
                    }
                    else
                    {
                        await server.StartAsync();
                    }
                },
                CancellationToken.None)
            .AsTask()
            .WaitAsync(ServerTestSupport.Timeout);
        await observed.Task.WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(server.IsStarted).IsTrue();
    }

    /// <summary>Verifies that an observer that fails on a later state ends its stream with that failure.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveIsStartedChanges_EndsWithObserverFailureAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        var observer = new StartRejectingObserver();
        await using var subscription = await server.ObserveIsStartedChanges().SubscribeAsync(observer, CancellationToken.None);

        await server.StartAsync();
        var result = await observer.Completion.WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(result.Exception).IsTypeOf<InvalidOperationException>();
        await Assert.That(server.IsStarted).IsTrue();
    }

    /// <summary>Accepts the stopped state and rejects the started state.</summary>
    private sealed class StartRejectingObserver : IObserverAsync<bool>
    {
        /// <summary>Receives the end of the stream.</summary>
        private readonly TaskCompletionSource<Result> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Gets the task that ends with the stream.</summary>
        internal Task<Result> Completion => _completion.Task;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        /// <inheritdoc/>
        public ValueTask OnCompletedAsync(Result result)
        {
            _ = _completion.TrySetResult(result);
            return ValueTask.CompletedTask;
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask OnErrorResumeAsync(Exception error, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        /// <inheritdoc/>
        public ValueTask OnNextAsync(bool value, CancellationToken cancellationToken) =>
            value ? ValueTask.FromException(new InvalidOperationException("Rejected.")) : ValueTask.CompletedTask;
    }
}
