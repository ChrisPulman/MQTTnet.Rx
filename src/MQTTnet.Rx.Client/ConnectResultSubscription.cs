// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Reports the answer of the broker to the current connection, when it is known, and to every later one.</summary>
/// <param name="client">The client to observe.</param>
/// <param name="observer">Receives the answers.</param>
internal sealed class ConnectResultSubscription(IMqttClient client, IObserver<MqttClientConnectResult> observer) : IDisposable
{
    /// <summary>Serializes the notifications.</summary>
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>The answer reported last.</summary>
    private MqttClientConnectResult? _reported;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => client.ConnectedAsync -= OnConnectedAsync;

    /// <summary>Observes the answers of the broker to the connections of a client.</summary>
    /// <param name="client">The client.</param>
    /// <returns>One answer for each successful connection.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<MqttClientConnectResult> Observe(IMqttClient client) =>
        Signal.Create<MqttClientConnectResult>(observer => new ConnectResultSubscription(client, observer).Start());

    /// <summary>Attaches to the client and reports its current connection.</summary>
    /// <returns>This subscription.</returns>
    private ConnectResultSubscription Start()
    {
        client.ConnectedAsync += OnConnectedAsync;
        if (client.IsConnected && MqttClientConnector.GetConnectResult(client) is { } result)
        {
            Report(result);
        }

        return this;
    }

    /// <summary>Reports a new connection.</summary>
    /// <param name="args">The event data.</param>
    /// <returns>A completed task.</returns>
    private Task OnConnectedAsync(MqttClientConnectedEventArgs args)
    {
        Report(args.ConnectResult);
        return Task.CompletedTask;
    }

    /// <summary>Reports an answer unless it was reported before.</summary>
    /// <param name="result">The answer.</param>
    private void Report(MqttClientConnectResult result)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_reported, result))
            {
                return;
            }

            _reported = result;
            observer.OnNext(result);
        }
    }
}
