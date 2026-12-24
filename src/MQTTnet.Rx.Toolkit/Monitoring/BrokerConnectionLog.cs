// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>
/// Reports the connection requests of the embedded broker and the answers to refused requests, which MQTTnet does not pass to its packet
/// events. It also remembers the protocol version of each connected client.
/// </summary>
/// <param name="outputs">The outputs of the session.</param>
internal sealed class BrokerConnectionLog(SessionOutputs outputs)
{
    /// <summary>Stores the protocol versions keyed by client identifier.</summary>
    private readonly ConcurrentDictionary<string, MqttProtocolVersion> _versions = new(StringComparer.Ordinal);

    /// <summary>Forgets a client that has left the broker.</summary>
    /// <param name="clientId">The client identifier.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Forget(string clientId) => _ = _versions.TryRemove(clientId, out _);

    /// <summary>Reports a packet of a connected client.</summary>
    /// <param name="direction">The direction seen from the broker.</param>
    /// <param name="args">The packet.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Report(MqttPacketFlowDirection direction, InterceptingPacketEventArgs args) =>
        Report(direction, args.ClientId, args.Packet, _versions.GetValueOrDefault(args.ClientId, MqttProtocolVersion.V500));

    /// <summary>Reports a connection request. The caller must be the last handler, so that the decision of the others is known.</summary>
    /// <param name="args">The request and its answer.</param>
    internal void Report(ValidatingConnectionEventArgs args)
    {
        var assigned = args.ProtocolVersion == MqttProtocolVersion.V500 ? args.AssignedClientIdentifier : null;
        var clientId = string.IsNullOrEmpty(args.ClientId) ? assigned ?? string.Empty : args.ClientId;
        Report(MqttPacketFlowDirection.Inbound, clientId, CreateRequest(args), args.ProtocolVersion);

        // MQTTnet refuses a client without an identifier after this event.
        var reasonCode = clientId.Length == 0 ? MqttConnectReasonCode.ClientIdentifierNotValid : args.ReasonCode;
        if (reasonCode == MqttConnectReasonCode.Success)
        {
            _versions[clientId] = args.ProtocolVersion;
            return;
        }

        var answer = new MqttConnAckPacket
        {
            ReturnCode = MqttConnectReasonCodeConverter.ToConnectReturnCode(reasonCode),
            ReasonCode = reasonCode,
            ReasonString = args.ReasonString,
            ServerReference = args.ServerReference,
            UserProperties = args.ResponseUserProperties,
        };
        Report(MqttPacketFlowDirection.Outbound, clientId, answer, args.ProtocolVersion);
    }

    /// <summary>Creates the CONNECT packet of a request. The event does not supply the will message.</summary>
    /// <param name="args">The request.</param>
    /// <returns>The packet with masked credentials.</returns>
    private static MqttConnectPacket CreateRequest(ValidatingConnectionEventArgs args)
    {
        const string mask = "***";
        return new()
        {
            ClientId = args.ClientId,
            CleanSession = args.CleanSession.GetValueOrDefault(true),
            KeepAlivePeriod = args.KeepAlivePeriod.GetValueOrDefault(),
            Username = string.IsNullOrEmpty(args.UserName) ? null : mask,
            Password = args.RawPassword is { Length: > 0 } ? "***"u8.ToArray() : null,
            AuthenticationMethod = args.AuthenticationMethod,
            AuthenticationData = args.AuthenticationData is { Length: > 0 } ? "***"u8.ToArray() : null,
            SessionExpiryInterval = args.SessionExpiryInterval,
            ReceiveMaximum = args.ReceiveMaximum,
            MaximumPacketSize = args.MaximumPacketSize,
            TopicAliasMaximum = args.TopicAliasMaximum,
            RequestProblemInformation = args.RequestProblemInformation,
            RequestResponseInformation = args.RequestResponseInformation,
            WillDelayInterval = args.WillDelayInterval,
            UserProperties = args.UserProperties,
        };
    }

    /// <summary>Reports a packet.</summary>
    /// <param name="direction">The direction seen from the broker.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="packet">The packet.</param>
    /// <param name="version">The protocol version of the connection.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Report(MqttPacketFlowDirection direction, string clientId, MqttPacket packet, MqttProtocolVersion version) =>
        outputs.BrokerPackets.OnNext(new(outputs.Now, direction, clientId, packet) { ProtocolVersion = version });
}
