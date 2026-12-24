// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
using StatusChannel = System.Threading.Channels.Channel;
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

/// <summary>Verifies that the connection status ends with the state of the client.</summary>
public sealed class ConnectionStatusTests
{
    /// <summary>The longest time to wait for a status.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Verifies that a change is reported when an observer still handles the first status.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ChangeDuringASlowObserverIsReportedAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        var statuses = StatusChannel.CreateUnbounded<bool>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var subscribing = SignalAsync.Return<IMqttClient>(client).ConnectionStatus().SubscribeAsync(
            async (status, cancellationToken) =>
            {
                await statuses.Writer.WriteAsync(status, cancellationToken);
                await release.Task.WaitAsync(cancellationToken);
            },
            CancellationToken.None);

        await Assert.That(await ReadAsync(statuses)).IsTrue();
        client.SetConnected(false);
        await client.RaiseDisconnectedAsync();
        release.SetResult();
        await using var subscription = await subscribing;

        await Assert.That(await ReadAsync(statuses)).IsFalse();
    }

    /// <summary>Verifies that a change is reported when it happens inside the observer.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ChangeInsideTheObserverIsReportedAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        List<bool> statuses = [];
        using var subscription = Signal.Emit<IMqttClient>(client).ConnectionStatus().Subscribe(status =>
        {
            statuses.Add(status);
            if (statuses.Count == 1)
            {
                client.SetConnected(false);
                _ = client.RaiseDisconnectedAsync();
            }
        });

        await Assert.That(statuses).IsEquivalentTo([true, false]);
    }

    /// <summary>Verifies that a late event does not leave an outdated status.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task LateDisconnectEventEndsWithTheCurrentStatusAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        List<bool> statuses = [];
        using var subscription = Signal.Emit<IMqttClient>(client).ConnectionStatus().Subscribe(statuses.Add);

        await client.RaiseDisconnectedAsync();

        await Assert.That(statuses).IsEquivalentTo([true, false, true]);
    }

    /// <summary>Verifies that a failure of the client sequence is forwarded.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ClientFailureIsForwardedAsync()
    {
        var clients = Signal.Fail<IMqttClient>(new InvalidOperationException("failed"));

        await Assert.That(async () => await clients.ConnectionStatus().CollectAsync(OperationTimeout)).Throws<InvalidOperationException>();
        await Assert.That(async () => await clients.ToAsyncSource().ConnectionStatus().ToObservable().CollectAsync(OperationTimeout))
            .Throws<InvalidOperationException>();
    }

    /// <summary>Reads the next status.</summary>
    /// <param name="statuses">The statuses.</param>
    /// <returns>The status.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<bool> ReadAsync(Channel<bool> statuses) => statuses.Reader.ReadAsync().AsTask().WaitAsync(OperationTimeout);
}
