// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Describes and redacts the MQTT packets that can carry credentials.</summary>
internal static class MqttPacketCredentials
{
    /// <summary>The text that replaces a credential.</summary>
    private const string Mask = "***";

    /// <summary>Describes a packet.</summary>
    /// <param name="packet">The packet to describe.</param>
    /// <param name="includeCredentials">Whether to print credentials.</param>
    /// <returns>The description.</returns>
    internal static string Describe(MqttPacket packet, bool includeCredentials) =>
        packet switch
        {
            MqttConnectPacket connect =>
                $"Connect: [ClientId={connect.ClientId}] [Username={Format(connect.Username, includeCredentials)}]"
                + $" [Password={Format(connect.Password, includeCredentials)}]"
                + $" [AuthenticationMethod={connect.AuthenticationMethod}]"
                + $" [AuthenticationData={Format(connect.AuthenticationData, includeCredentials)}]"
                + $" [KeepAlivePeriod={connect.KeepAlivePeriod}] [CleanSession={connect.CleanSession}]"
                + $" [WillTopic={connect.WillTopic}]",
            MqttConnAckPacket connAck =>
                $"{connAck} [AuthenticationMethod={connAck.AuthenticationMethod}]"
                + $" [AuthenticationData={Format(connAck.AuthenticationData, includeCredentials)}]",
            MqttAuthPacket auth =>
                $"Auth: [ReasonCode={auth.ReasonCode}] [ReasonString={auth.ReasonString}]"
                + $" [AuthenticationMethod={auth.AuthenticationMethod}]"
                + $" [AuthenticationData={Format(auth.AuthenticationData, includeCredentials)}]",
            _ => $"{packet}",
        };

    /// <summary>Replaces the credentials of a packet.</summary>
    /// <param name="packet">The packet to change.</param>
    internal static void Redact(MqttPacket? packet)
    {
        switch (packet)
        {
            case MqttConnectPacket connect:
                {
                    connect.Username = Format(connect.Username, false);
                    connect.Password = Redact(connect.Password);
                    connect.AuthenticationData = Redact(connect.AuthenticationData);
                    break;
                }

            case MqttConnAckPacket connAck:
                {
                    connAck.AuthenticationData = Redact(connAck.AuthenticationData);
                    break;
                }

            case MqttAuthPacket auth:
                {
                    auth.AuthenticationData = Redact(auth.AuthenticationData);
                    break;
                }
        }
    }

    /// <summary>Replaces binary credentials.</summary>
    /// <param name="value">The credential bytes.</param>
    /// <returns>The mask, or the original value when it holds no data.</returns>
    private static byte[]? Redact(byte[]? value) => value is { Length: > 0 } ? "***"u8.ToArray() : value;

    /// <summary>Formats a text credential.</summary>
    /// <param name="value">The credential.</param>
    /// <param name="includeCredentials">Whether to print the credential.</param>
    /// <returns>The credential, its mask, or the original value when it holds no data.</returns>
    private static string? Format(string? value, bool includeCredentials) =>
        includeCredentials || string.IsNullOrEmpty(value) ? value : Mask;

    /// <summary>Formats a binary credential as text or hexadecimal.</summary>
    /// <param name="value">The credential bytes.</param>
    /// <param name="includeCredentials">Whether to print the credential.</param>
    /// <returns>The credential or its mask.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static string? Format(byte[]? value, bool includeCredentials) =>
        Format(PayloadInspector.Decode(value ?? []), includeCredentials);
}
