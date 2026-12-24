// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Reports the current connection status of a client and every change.</summary>
/// <param name="client">The client to observe.</param>
/// <param name="observer">Receives the status.</param>
internal sealed class ConnectionStatusSubscription(IMqttClient client, IObserver<bool> observer) : IDisposable
{
    /// <summary>Serializes the notifications, so that the last one matches the state of the client.</summary>
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <inheritdoc/>
    public void Dispose()
    {
        client.ConnectedAsync -= OnConnectedAsync;
        client.DisconnectedAsync -= OnDisconnectedAsync;
    }

    /// <summary>Observes the status of every client in a sequence.</summary>
    /// <param name="clients">The clients.</param>
    /// <returns>The distinct status changes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<bool> Observe(IObservable<IMqttClient> clients) =>
        clients
            .Distinct()
            .SelectMany(static client => Signal.Create<bool>(observer =>
                new ConnectionStatusSubscription(client, observer).Start()))
            .DistinctUntilChanged();

    /// <summary>Attaches to the client and reports its current status.</summary>
    /// <returns>This subscription.</returns>
    private ConnectionStatusSubscription Start()
    {
        client.ConnectedAsync += OnConnectedAsync;
        client.DisconnectedAsync += OnDisconnectedAsync;
        lock (_gate)
        {
            observer.OnNext(client.IsConnected);
        }

        return this;
    }

    /// <summary>Reports a new connection.</summary>
    /// <param name="args">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnConnectedAsync(MqttClientConnectedEventArgs args) => Report(true);

    /// <summary>Reports a lost connection.</summary>
    /// <param name="args">The event data.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs args) => Report(false);

    /// <summary>Reports a change and the state that followed it.</summary>
    /// <param name="status">The status of the event.</param>
    /// <returns>A completed task.</returns>
    /// <remarks>MQTTnet raises the disconnect event in the background, so the client can be connected again when it
    /// arrives.</remarks>
    private Task Report(bool status)
    {
        lock (_gate)
        {
            observer.OnNext(status);
            observer.OnNext(client.IsConnected);
        }

        return Task.CompletedTask;
    }
}
