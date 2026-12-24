// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Reports the redirects of one client to one observer.</summary>
internal sealed class ServerRedirectSubscription : IDisposable
{
    /// <summary>The MQTT client.</summary>
    private readonly IMqttClient _client;

    /// <summary>The observer.</summary>
    private readonly IObserver<MqttServerRedirect> _observer;

    /// <summary>The redirect of the connection that is about to close.</summary>
    private MqttServerRedirect? _closingRedirect;

    /// <summary>Initializes a new instance of the <see cref="ServerRedirectSubscription"/> class.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="observer">The observer.</param>
    internal ServerRedirectSubscription(IMqttClient client, IObserver<MqttServerRedirect> observer)
    {
        _client = client;
        _observer = observer;
        client.InspectPacketAsync += HandlePacketAsync;
        client.DisconnectedAsync += HandleDisconnectedAsync;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.InspectPacketAsync -= HandlePacketAsync;
        _client.DisconnectedAsync -= HandleDisconnectedAsync;
    }

    /// <summary>Remembers the redirect of a DISCONNECT packet, because the disconnection details do not contain it.</summary>
    /// <param name="args">The inspected packet.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task HandlePacketAsync(InspectMqttPacketEventArgs args)
    {
        if (ServerRedirectReader.TryRead(args, out var redirect))
        {
            Volatile.Write(ref _closingRedirect, redirect);
        }

        return Task.CompletedTask;
    }

    /// <summary>Reports the redirect of the disconnection, if any.</summary>
    /// <param name="args">The disconnection details.</param>
    /// <returns>A completed task.</returns>
    private Task HandleDisconnectedAsync(MqttClientDisconnectedEventArgs args)
    {
        var redirect = Interlocked.Exchange(ref _closingRedirect, null);
        if (redirect is not null || args.TryGetServerRedirect(out redirect))
        {
            _observer.OnNext(redirect);
        }

        return Task.CompletedTask;
    }
}
