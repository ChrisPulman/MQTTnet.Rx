// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Makes a client use the keep alive that the broker demands. MQTTnet reads the period of its ping requests only
/// from the options, so the options hold the demanded value while the connection lasts.</summary>
/// <param name="client">The MQTT client.</param>
internal sealed class ServerKeepAlive(IMqttClient client)
{
    /// <summary>Holds one instance for each client, for as long as the client is alive.</summary>
    private static readonly ConditionalWeakTable<IMqttClient, ServerKeepAlive> Instances = [];

    /// <summary>The options that hold the demanded value, or null.</summary>
    private MqttClientOptions? _changedOptions;

    /// <summary>The value that the options had before.</summary>
    private TimeSpan _configured;

    /// <summary>The value that the broker demanded.</summary>
    private TimeSpan _demanded;

    /// <summary>Follows the connections of a client. Further calls for the same client have no effect.</summary>
    /// <param name="client">The MQTT client.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Follow(IMqttClient client) => _ = Instances.GetValue(client, Create);

    /// <summary>Creates the instance of a client.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <returns>The instance.</returns>
    private static ServerKeepAlive Create(IMqttClient client)
    {
        var instance = new ServerKeepAlive(client);
        client.ConnectingAsync += instance.OnConnectingAsync;
        return instance;
    }

    /// <summary>Restores the options and waits for the answer to a new connection request.</summary>
    /// <param name="args">The event data.</param>
    /// <returns>A completed task.</returns>
    private Task OnConnectingAsync(MqttClientConnectingEventArgs args)
    {
        Restore();

        // The previous attempt can have ended without an answer.
        client.InspectPacketAsync -= OnPacketAsync;
        if (args.ClientOptions.ProtocolVersion == MqttProtocolVersion.V500)
        {
            client.InspectPacketAsync += OnPacketAsync;
        }

        return Task.CompletedTask;
    }

    /// <summary>Reads the answer of the broker. MQTTnet waits for this method before it uses the options.</summary>
    /// <param name="args">The inspected packet.</param>
    /// <returns>A completed task.</returns>
    private Task OnPacketAsync(InspectMqttPacketEventArgs args)
    {
        if (args.Direction == MqttPacketFlowDirection.Inbound && new MqttPacketDecoder(MqttPacketTraceOptions.Default).Decode(args).Packet is MqttConnAckPacket answer)
        {
            // Copying each later packet for the inspection would only cost time.
            client.InspectPacketAsync -= OnPacketAsync;
            Apply(client.Options, TimeSpan.FromSeconds(answer.ServerKeepAlive));
        }

        return Task.CompletedTask;
    }

    /// <summary>Uses the demanded period unless the client sends its ping requests more often anyway.</summary>
    /// <param name="options">The options of the connection.</param>
    /// <param name="demanded">The demanded period, or zero when the broker accepts the configured one.</param>
    private void Apply(MqttClientOptions options, TimeSpan demanded)
    {
        var configured = options.KeepAlivePeriod;
        if (demanded == TimeSpan.Zero || (configured != TimeSpan.Zero && configured <= demanded))
        {
            return;
        }

        _configured = configured;
        _demanded = demanded;
        _changedOptions = options;
        options.KeepAlivePeriod = demanded;
    }

    /// <summary>Gives the options their configured value back unless somebody else has changed them.</summary>
    private void Restore()
    {
        if (_changedOptions is { } options && options.KeepAlivePeriod == _demanded)
        {
            options.KeepAlivePeriod = _configured;
        }

        _changedOptions = null;
    }
}
