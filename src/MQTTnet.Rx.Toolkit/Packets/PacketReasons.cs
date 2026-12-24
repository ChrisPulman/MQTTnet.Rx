// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Diagnostics;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Reads the reason codes of control packets and explains them.</summary>
internal static class PacketReasons
{
    /// <summary>The first reason code that reports a failure.</summary>
    internal const int FirstFailure = 0x80;

    /// <summary>The number of different codes explained for one packet.</summary>
    private const int MaximumExplanations = 8;

    /// <summary>Stores the reason codes that correspond to the return codes 0 to 5 of MQTT 3.</summary>
    private static readonly MqttConnectReasonCode[] ReturnCodes =
    [
        MqttConnectReasonCode.Success,
        MqttConnectReasonCode.UnsupportedProtocolVersion,
        MqttConnectReasonCode.ClientIdentifierNotValid,
        MqttConnectReasonCode.ServerUnavailable,
        MqttConnectReasonCode.BadUserNameOrPassword,
        MqttConnectReasonCode.NotAuthorized,
    ];

    /// <summary>Stores the explanations that apply only to a packet and not to the outcome of an operation.</summary>
    private static readonly FrozenDictionary<string, string> PacketMeanings = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ContinueAuthentication"] = "the login needs another step",
        ["DisconnectWithWillMessage"] = "the client asks the broker to publish its will message",
        ["GrantedQoS0"] = "the broker delivers messages at most once",
        ["GrantedQoS1"] = "the broker delivers messages at least once",
        ["GrantedQoS2"] = "the broker delivers messages exactly once",
        ["NormalDisconnection"] = "the connection was closed as planned",
        ["ReAuthenticate"] = "the client starts a new login on the open connection",
        ["Success"] = "accepted",
        ["UnspecifiedError"] = "the sender gives no reason, so check its log",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Reads the outcome reported by a packet.</summary>
    /// <param name="packet">The decoded packet.</param>
    /// <returns>The outcome, or null when the packet type has no reason code.</returns>
    internal static PacketReason? Read(MqttPacket packet) => packet switch
    {
        MqttConnAckPacket { ReturnCode: > MqttConnectReturnCode.ConnectionAccepted, ReasonCode: MqttConnectReasonCode.Success } connAck => Create(connAck.ReturnCode),
        MqttConnAckPacket connAck => Create(connAck.ReasonCode, (int)connAck.ReasonCode, connAck.ReasonString),
        MqttPubAckPacket pubAck => Create(pubAck.ReasonCode, (int)pubAck.ReasonCode, pubAck.ReasonString),
        MqttPubRecPacket pubRec => Create(pubRec.ReasonCode, (int)pubRec.ReasonCode, pubRec.ReasonString),
        MqttPubRelPacket pubRel => Create(pubRel.ReasonCode, (int)pubRel.ReasonCode, pubRel.ReasonString),
        MqttPubCompPacket pubComp => Create(pubComp.ReasonCode, (int)pubComp.ReasonCode, pubComp.ReasonString),
        MqttDisconnectPacket disconnect => Create(disconnect.ReasonCode, (int)disconnect.ReasonCode, disconnect.ReasonString),
        MqttAuthPacket auth => Create(auth.ReasonCode, (int)auth.ReasonCode, auth.ReasonString),
        _ => ReadAcknowledgement(packet),
    };

    /// <summary>Reads the outcome of a packet that answers several topic filters.</summary>
    /// <param name="packet">The decoded packet.</param>
    /// <returns>The outcome, or null when the packet type has no reason codes.</returns>
    private static PacketReason? ReadAcknowledgement(MqttPacket packet) => packet switch
    {
        MqttSubAckPacket { ReasonCodes.Count: > 0 } subAck => Create(subAck.ReasonCodes, static code => (int)code, subAck.ReasonString),
        MqttUnsubAckPacket { ReasonCodes.Count: > 0 } unsubAck => Create(unsubAck.ReasonCodes, static code => (int)code, unsubAck.ReasonString),
        _ => null,
    };

    /// <summary>Describes the return code of a refused MQTT 3 connection.</summary>
    /// <param name="code">The return code.</param>
    /// <returns>The outcome.</returns>
    private static PacketReason Create(MqttConnectReturnCode code)
    {
        var value = (int)code;
        var name = value < ReturnCodes.Length ? ReturnCodes[value].ToString() : code.ToString();
        return new(name, Explain(name, value), true);
    }

    /// <summary>Describes one reason code.</summary>
    /// <param name="code">The reason code.</param>
    /// <param name="value">The number of the code.</param>
    /// <param name="reasonString">The explanation supplied by the sender.</param>
    /// <returns>The outcome.</returns>
    private static PacketReason Create(Enum code, int value, string? reasonString)
    {
        var name = code.ToString();
        return new(name, AppendReasonString(new(Explain(name, value)), reasonString), value >= FirstFailure);
    }

    /// <summary>Describes the reason codes of a packet with several topic filters.</summary>
    /// <typeparam name="T">The reason code type.</typeparam>
    /// <param name="codes">The reason codes.</param>
    /// <param name="getValue">Gets the number of a code.</param>
    /// <param name="reasonString">The explanation supplied by the sender.</param>
    /// <returns>The outcome. Each code is listed once.</returns>
    private static PacketReason Create<T>(List<T> codes, Func<T, int> getValue, string? reasonString)
        where T : struct, Enum
    {
        List<string> names = [];
        var explanation = new StringBuilder();
        var isFailure = false;
        foreach (var code in codes)
        {
            var name = code.ToString();
            var value = getValue(code);
            isFailure |= value >= FirstFailure;
            if (names.Count == MaximumExplanations || names.Contains(name))
            {
                continue;
            }

            _ = explanation.Append(names.Count == 0 ? string.Empty : "; ").Append(Explain(name, value));
            names.Add(name);
        }

        return new(string.Join(", ", names), AppendReasonString(explanation, reasonString), isFailure);
    }

    /// <summary>Adds the explanation supplied by the sender.</summary>
    /// <param name="text">The text to extend.</param>
    /// <param name="reasonString">The explanation, when present.</param>
    /// <returns>The complete text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string AppendReasonString(StringBuilder text, string? reasonString) =>
        (string.IsNullOrWhiteSpace(reasonString) ? text : text.Append(". The sender says: \"").Append(reasonString).Append('"')).ToString();

    /// <summary>Describes a reason code by its name, its number and its meaning.</summary>
    /// <param name="name">The code name.</param>
    /// <param name="value">The code number.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Explain(string name, int value) =>
        string.Create(CultureInfo.InvariantCulture, $"{name} (0x{value:X2}): {PacketMeanings.GetValueOrDefault(name) ?? MqttReasonDescriber.FindHint(name) ?? "MQTT does not define this code"}");
}
