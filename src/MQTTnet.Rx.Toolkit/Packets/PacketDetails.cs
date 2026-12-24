// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Text;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.Packets;

/// <summary>Describes the content of an observed packet.</summary>
internal static class PacketDetails
{
    /// <summary>The number of bytes in one line of a hexadecimal view.</summary>
    private const int BytesPerLine = 16;

    /// <summary>The first printable ASCII character.</summary>
    private const byte FirstPrintable = 0x20;

    /// <summary>The last printable ASCII character.</summary>
    private const byte LastPrintable = 0x7E;

    /// <summary>The name of the user property rows.</summary>
    private const string UserProperty = "User property";

    /// <summary>The name of the session expiry row.</summary>
    private const string SessionExpiry = "Session expiry";

    /// <summary>The name of the authentication method row.</summary>
    private const string AuthenticationMethod = "Authentication method";

    /// <summary>The name of the authentication data row.</summary>
    private const string AuthenticationData = "Authentication data";

    /// <summary>The unit of durations.</summary>
    private const string Seconds = " s";

    /// <summary>The unit of sizes.</summary>
    private const string Bytes = " bytes";

    /// <summary>Lists the values of a packet.</summary>
    /// <param name="entry">The observed packet.</param>
    /// <returns>The values that the packet contains.</returns>
    internal static IReadOnlyList<PacketField> GetFields(PacketEntry entry)
    {
        var fields = new PacketFieldList();
        fields.Add("Packet", $"{entry.Name}, {entry.DirectionText.ToLowerInvariant()} by the {entry.Source.ToLowerInvariant()}");
        fields.Add("Time", entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.ffffff zzz", CultureInfo.InvariantCulture));
        fields.Add("Client", entry.ClientId);
        fields.AddIdentifier("Packet identifier", entry.PacketIdentifier ?? 0);
        fields.Add("Size", entry.Length ?? 0, Bytes);
        fields.Add("Decoding error", entry.DecodeError);
        AddPacket(fields, entry);
        return fields.Fields;
    }

    /// <summary>Gets the kept part of a message payload as text.</summary>
    /// <param name="entry">The observed packet.</param>
    /// <returns>The text, or an empty text when the packet has no payload.</returns>
    internal static string GetPayloadText(PacketEntry entry) =>
        entry.Packet is MqttPublishPacket publish ? PayloadInspector.Decode(publish.Payload.ToArray()) : string.Empty;

    /// <summary>Formats the kept bytes of a packet, or of its payload when the packet bytes are not available.</summary>
    /// <param name="entry">The observed packet.</param>
    /// <returns>Lines with the offset, the hexadecimal values and the printable characters.</returns>
    internal static string GetHexView(PacketEntry entry)
    {
        var data = entry.Raw.IsEmpty && entry.Packet is MqttPublishPacket publish ? publish.Payload.ToArray() : entry.Raw;
        var text = new StringBuilder();
        for (var offset = 0; offset < data.Length; offset += BytesPerLine)
        {
            AppendLine(text, data.Span[offset..Math.Min(offset + BytesPerLine, data.Length)], offset);
        }

        return text.ToString();
    }

    /// <summary>Formats a topic filter with its options.</summary>
    /// <param name="filter">The topic filter.</param>
    /// <returns>The text.</returns>
    private static string FormatFilter(MqttTopicFilter filter)
    {
        var noLocal = filter.NoLocal ? ", no local" : string.Empty;
        var retain = filter.RetainAsPublished ? ", retain as published" : string.Empty;
        return $"{filter.Topic}, QoS {(int)filter.QualityOfServiceLevel}{noLocal}{retain}, {filter.RetainHandling}";
    }

    /// <summary>Adds one line of a hexadecimal view.</summary>
    /// <param name="text">The text to extend.</param>
    /// <param name="line">The bytes of the line.</param>
    /// <param name="offset">The position of the first byte.</param>
    private static void AppendLine(StringBuilder text, ReadOnlySpan<byte> line, int offset)
    {
        _ = text.Append(CultureInfo.InvariantCulture, $"{offset:X4}  ");
        for (var index = 0; index < BytesPerLine; index++)
        {
            _ = index < line.Length ? text.Append(CultureInfo.InvariantCulture, $"{line[index]:X2} ") : text.Append("   ");
        }

        _ = text.Append(' ');
        foreach (var value in line)
        {
            _ = text.Append(value is >= FirstPrintable and <= LastPrintable ? (char)value : '.');
        }

        _ = text.Append('\n');
    }

    /// <summary>Adds the values that belong to the packet type.</summary>
    /// <param name="fields">The rows to extend.</param>
    /// <param name="entry">The observed packet.</param>
    private static void AddPacket(PacketFieldList fields, PacketEntry entry)
    {
        switch (entry.Packet)
        {
            case MqttPublishPacket publish:
                {
                    AddPublish(fields, publish, entry);
                    break;
                }

            case MqttConnectPacket connect:
                {
                    AddConnect(fields, connect);
                    AddWill(fields, connect);
                    break;
                }

            case MqttConnAckPacket connAck:
                {
                    fields.Add(entry.Reason);
                    AddConnAck(fields, connAck);
                    break;
                }

            case MqttSubscribePacket subscribe:
                {
                    AddSubscribe(fields, subscribe);
                    break;
                }

            case MqttUnsubscribePacket unsubscribe:
                {
                    fields.Add("Topic filters", entry.Topic);
                    fields.Add(UserProperty, unsubscribe.UserProperties);
                    break;
                }

            case null:
                {
                    fields.Add("Content", entry.DecodeError is null ? "Not kept, because the packet is too large or not valid." : null);
                    break;
                }

            default:
                {
                    fields.Add(entry.Reason);
                    AddAcknowledgement(fields, entry.Packet);
                    break;
                }
        }
    }

    /// <summary>Adds the values of a packet whose main content is a reason code.</summary>
    /// <param name="fields">The rows to extend.</param>
    /// <param name="packet">The packet.</param>
    private static void AddAcknowledgement(PacketFieldList fields, MqttPacket packet)
    {
        switch (packet)
        {
            case MqttAuthPacket auth:
                {
                    fields.Add(AuthenticationMethod, auth.AuthenticationMethod);
                    fields.AddSecret(AuthenticationData, auth.AuthenticationData is { Length: > 0 });
                    fields.Add(UserProperty, auth.UserProperties);
                    break;
                }

            case MqttDisconnectPacket disconnect:
                {
                    fields.Add(SessionExpiry, disconnect.SessionExpiryInterval, Seconds);
                    fields.Add("Other broker", disconnect.ServerReference);
                    fields.Add(UserProperty, disconnect.UserProperties);
                    break;
                }

            default:
                {
                    fields.Add(UserProperty, GetUserProperties(packet));
                    break;
                }
        }
    }

    /// <summary>Gets the user properties of an acknowledgement.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The user properties, or null when the packet has none.</returns>
    private static List<MqttUserProperty>? GetUserProperties(MqttPacket packet) => packet switch
    {
        MqttPubAckPacket pubAck => pubAck.UserProperties,
        MqttPubRecPacket pubRec => pubRec.UserProperties,
        MqttPubRelPacket pubRel => pubRel.UserProperties,
        MqttPubCompPacket pubComp => pubComp.UserProperties,
        MqttSubAckPacket subAck => subAck.UserProperties,
        MqttUnsubAckPacket unsubAck => unsubAck.UserProperties,
        _ => null,
    };

    /// <summary>Adds the values of a message.</summary>
    /// <param name="fields">The rows to extend.</param>
    /// <param name="publish">The packet.</param>
    /// <param name="entry">The observed packet.</param>
    private static void AddPublish(PacketFieldList fields, MqttPublishPacket publish, PacketEntry entry)
    {
        fields.Add("Topic", entry.Topic);
        fields.Add("Quality of service", entry.QualityOfService);
        fields.Add("Duplicate", publish.Dup);
        fields.Add("Retain", publish.Retain);
        fields.Add("Payload size", entry.PayloadLength, Bytes);
        fields.AddIdentifier("Topic alias", publish.TopicAlias);
        fields.Add("Content type", publish.ContentType);
        fields.Add("Payload format", publish.PayloadFormatIndicator == MqttPayloadFormatIndicator.Unspecified ? null : publish.PayloadFormatIndicator.ToString());
        fields.Add("Message expiry", publish.MessageExpiryInterval, Seconds);
        fields.Add("Response topic", publish.ResponseTopic);
        fields.Add("Correlation data", publish.CorrelationData);
        fields.Add("Subscription identifiers", string.Join(", ", publish.SubscriptionIdentifiers ?? []));
        fields.Add(UserProperty, publish.UserProperties);
    }

    /// <summary>Adds the values of a connection request.</summary>
    /// <param name="fields">The rows to extend.</param>
    /// <param name="connect">The packet.</param>
    private static void AddConnect(PacketFieldList fields, MqttConnectPacket connect)
    {
        fields.Add("Clean start", connect.CleanSession);
        fields.Add("Keep alive", connect.KeepAlivePeriod == 0 ? "switched off" : $"{connect.KeepAlivePeriod}{Seconds}");
        fields.AddSecret("User name", !string.IsNullOrEmpty(connect.Username));
        fields.AddSecret("Password", connect.Password is { Length: > 0 });
        fields.Add(AuthenticationMethod, connect.AuthenticationMethod);
        fields.AddSecret(AuthenticationData, connect.AuthenticationData is { Length: > 0 });
        fields.Add(SessionExpiry, connect.SessionExpiryInterval, Seconds);
        fields.Add("Receive maximum", connect.ReceiveMaximum, string.Empty);
        fields.Add("Maximum packet size", connect.MaximumPacketSize, Bytes);
        fields.Add("Topic alias maximum", connect.TopicAliasMaximum, string.Empty);
        fields.Add(UserProperty, connect.UserProperties);
    }

    /// <summary>Adds the will message of a connection request.</summary>
    /// <param name="fields">The rows to extend.</param>
    /// <param name="connect">The packet.</param>
    private static void AddWill(PacketFieldList fields, MqttConnectPacket connect)
    {
        if (!connect.WillFlag)
        {
            return;
        }

        fields.Add("Will topic", connect.WillTopic);
        fields.Add("Will quality of service", ((int)connect.WillQoS).ToString(CultureInfo.InvariantCulture));
        fields.Add("Will retain", connect.WillRetain);
        fields.Add("Will payload", PayloadInspector.Decode(connect.WillMessage ?? []));
        fields.Add("Will delay", connect.WillDelayInterval, Seconds);
        fields.Add("Will expiry", connect.WillMessageExpiryInterval, Seconds);
        fields.Add("Will content type", connect.WillContentType);
        fields.Add("Will response topic", connect.WillResponseTopic);
        fields.Add("Will user property", connect.WillUserProperties);
    }

    /// <summary>Adds the values of the answer to a connection request.</summary>
    /// <param name="fields">The rows to extend.</param>
    /// <param name="connAck">The packet.</param>
    private static void AddConnAck(PacketFieldList fields, MqttConnAckPacket connAck)
    {
        fields.Add("Session present", connAck.IsSessionPresent);
        fields.Add("Assigned client", connAck.AssignedClientIdentifier);
        fields.Add("Keep alive", connAck.ServerKeepAlive, Seconds);
        fields.Add(SessionExpiry, connAck.SessionExpiryInterval, Seconds);
        fields.Add("Receive maximum", connAck.ReceiveMaximum, string.Empty);
        fields.Add("Maximum packet size", connAck.MaximumPacketSize, Bytes);
        fields.Add("Topic alias maximum", connAck.TopicAliasMaximum, string.Empty);
        fields.Add(AuthenticationMethod, connAck.AuthenticationMethod);
        fields.AddSecret(AuthenticationData, connAck.AuthenticationData is { Length: > 0 });
        fields.Add("Response information", connAck.ResponseInformation);
        fields.Add("Other broker", connAck.ServerReference);
        fields.Add(UserProperty, connAck.UserProperties);
    }

    /// <summary>Adds the values of a subscription request.</summary>
    /// <param name="fields">The rows to extend.</param>
    /// <param name="subscribe">The packet.</param>
    private static void AddSubscribe(PacketFieldList fields, MqttSubscribePacket subscribe)
    {
        foreach (var filter in subscribe.TopicFilters)
        {
            fields.Add("Topic filter", FormatFilter(filter));
        }

        fields.AddIdentifier("Subscription identifier", subscribe.SubscriptionIdentifier);
        fields.Add(UserProperty, subscribe.UserProperties);
    }
}
