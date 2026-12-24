// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Packets;
using MQTTnet.Protocol;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Combines an MQTT reason code with the broker's explanation and a short hint.</summary>
internal static class MqttReasonDescriber
{
    /// <summary>Stores the hints keyed by reason code name, because the same names occur in several packet types.</summary>
    private static readonly FrozenDictionary<string, string> Hints = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["AdministrativeAction"] = "an administrator or a rule of the broker closed the connection",
        ["BadAuthenticationMethod"] = "the broker does not support this authentication method",
        ["BadUserNameOrPassword"] = "check the user name and password",
        ["Banned"] = "the broker blocks this client",
        ["ClientIdentifierNotValid"] = "use another client identifier",
        ["ConnectionRateExceeded"] = "wait before the next attempt",
        ["ImplementationSpecificError"] = "the packet is valid, but the receiver does not process it",
        ["KeepAliveTimeout"] = "the broker received no packet within the keep alive period",
        ["MalformedPacket"] = "the packet does not follow the MQTT format",
        ["MaximumConnectTime"] = "the time allowed for one connection has ended",
        ["MessageRateTooHigh"] = "publish less often",
        ["NoMatchingSubscribers"] = "no client subscribes to this topic",
        ["NoSubscriptionExisted"] = "the client had no such subscription",
        ["NotAuthorized"] = "check the access rules of the broker",
        ["PacketIdentifierInUse"] = "an earlier exchange with this packet identifier has not ended",
        ["PacketIdentifierNotFound"] = "the receiver does not know this packet identifier, for example after it lost the session",
        ["PacketTooLarge"] = "the message exceeds the broker's packet limit",
        ["PayloadFormatInvalid"] = "the payload does not match its format indicator",
        ["ProtocolError"] = "MQTT does not allow this packet or one of its values here",
        ["QosNotSupported"] = "use a lower quality of service",
        ["QoSNotSupported"] = "use a lower quality of service",
        ["QuotaExceeded"] = "a broker limit has been reached",
        ["ReceiveMaximumExceeded"] = "too many messages were sent without waiting for their acknowledgement",
        ["RetainNotSupported"] = "publish without the retain flag",
        ["ServerBusy"] = "try again later",
        ["ServerMoved"] = "use the address supplied by the broker",
        ["ServerShuttingDown"] = "the broker is stopping",
        ["ServerUnavailable"] = "try again later",
        ["SessionTakenOver"] = "another client connected with the same client identifier",
        ["SharedSubscriptionsNotSupported"] = "use a filter without $share",
        ["SubscriptionIdentifiersNotSupported"] = "subscribe without an identifier",
        ["TopicAliasInvalid"] = "the topic alias is 0 or above the agreed maximum",
        ["TopicFilterInvalid"] = "check the topic filter",
        ["TopicNameInvalid"] = "check the topic",
        ["UnsupportedProtocolVersion"] = "select another MQTT version",
        ["UseAnotherServer"] = "use the address supplied by the broker",
        ["WildcardSubscriptionsNotSupported"] = "use a filter without wildcards",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Describes a broker answer in one line.</summary>
    /// <param name="code">The reason code.</param>
    /// <param name="reasonString">The broker's explanation.</param>
    /// <param name="userProperties">The user properties sent with the answer.</param>
    /// <returns>The code name followed by the available details.</returns>
    internal static string Describe(Enum code, string? reasonString, IReadOnlyCollection<MqttUserProperty>? userProperties)
    {
        var name = (code is MqttClientConnectResultCode result ? Normalize(result) : code).ToString();
        var text = new StringBuilder(name);
        if (!string.IsNullOrWhiteSpace(reasonString))
        {
            _ = text.Append(" \"").Append(reasonString).Append('"');
        }

        AppendProperties(text, userProperties ?? []);
        if (FindHint(name) is { } hint)
        {
            _ = text.Append(" (").Append(hint).Append(')');
        }

        return text.ToString();
    }

    /// <summary>Corrects the answer of an MQTT 3 broker to a newer protocol version. It uses return code 1, which has no name in MQTT 5.</summary>
    /// <param name="code">The result of CONNECT.</param>
    /// <returns>The corrected result.</returns>
    internal static MqttClientConnectResultCode Normalize(MqttClientConnectResultCode code) =>
        (int)code == (int)MqttConnectReturnCode.ConnectionRefusedUnacceptableProtocolVersion ? MqttClientConnectResultCode.UnsupportedProtocolVersion : code;

    /// <summary>Finds the hint for a reason code.</summary>
    /// <param name="name">The name of the reason code.</param>
    /// <returns>The hint, or null when the name has none.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string? FindHint(string name) => Hints.GetValueOrDefault(name);

    /// <summary>Adds the user properties as name and value pairs.</summary>
    /// <param name="text">The text to extend.</param>
    /// <param name="userProperties">The user properties.</param>
    private static void AppendProperties(StringBuilder text, IReadOnlyCollection<MqttUserProperty> userProperties)
    {
        if (userProperties.Count == 0)
        {
            return;
        }

        var separator = " [";
        foreach (var property in userProperties)
        {
            _ = text.Append(separator)
                .Append(property.Name)
                .Append('=')
                .Append(Encoding.UTF8.GetString(property.ValueBuffer.Span));
            separator = ", ";
        }

        _ = text.Append(']');
    }
}
