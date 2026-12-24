// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Creates the texts of the broker tables.</summary>
internal static class BrokerFormat
{
    /// <summary>Explains why the broker refuses a connection.</summary>
    /// <param name="args">The event data after the access rules have been applied.</param>
    /// <returns>The user, the address and the reason, or null when the client can connect.</returns>
    internal static string? DescribeDenial(ValidatingConnectionEventArgs args)
    {
        string reason;
        if (args.ReasonCode != MqttConnectReasonCode.Success)
        {
            reason = MqttReasonDescriber.Describe(args.ReasonCode, args.ReasonString, null);
        }
        else if (string.IsNullOrEmpty(args.ClientId) && args.ProtocolVersion != MqttProtocolVersion.V500)
        {
            // MQTTnet checks this after the event.
            reason = "ClientIdentifierNotValid (the embedded broker needs a client ID from MQTT 3 clients)";
        }
        else
        {
            return null;
        }

        var user = string.IsNullOrEmpty(args.UserName) ? "Without a user name" : $"User {args.UserName}";
        return $"{user} from {DescribeHost(args.RemoteEndPoint)}: {reason}";
    }

    /// <summary>Describes how long a session stays after its client disconnects.</summary>
    /// <param name="seconds">The expiry interval in seconds.</param>
    /// <returns>The text.</returns>
    internal static string DescribeExpiry(uint seconds) => seconds switch
    {
        0 => "Not set",
        uint.MaxValue => "Never",
        _ => $"After {TimeSpan.FromSeconds(seconds):c}",
    };

    /// <summary>Gets the address of a client without its port, because the port changes with every connection.</summary>
    /// <param name="endPoint">The remote endpoint.</param>
    /// <returns>The address.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string DescribeHost(EndPoint? endPoint) => endPoint is IPEndPoint address ? $"{address.Address}" : $"{endPoint}";

    /// <summary>Summarizes the load in two lines.</summary>
    /// <param name="statistics">The current load.</param>
    /// <param name="previous">The previous load, from which the message rates are calculated, or null.</param>
    /// <returns>The text.</returns>
    internal static string DescribeLoad(BrokerStatistics statistics, BrokerStatistics? previous)
    {
        var traffic = statistics.Traffic;
        var seconds = (statistics.CapturedAt - (previous?.CapturedAt ?? statistics.CapturedAt)).TotalSeconds;
        var before = previous?.Traffic ?? traffic;
        var received = GetRate(traffic.MessagesReceived - before.MessagesReceived, seconds);
        var sent = GetRate(traffic.MessagesSent - before.MessagesSent, seconds);
        return $"Clients: {statistics.ConnectedClients:N0}, sessions: {statistics.Sessions:N0}, subscriptions: {statistics.Subscriptions:N0}, "
            + $"retained messages: {statistics.RetainedMessages:N0}{Environment.NewLine}"
            + $"Messages received: {traffic.MessagesReceived:N0}, {received:N1}/s ({ByteSize.Format(traffic.BytesReceived)}), "
            + $"sent: {traffic.MessagesSent:N0}, {sent:N1}/s ({ByteSize.Format(traffic.BytesSent)})";
    }

    /// <summary>Summarizes the problems in one line.</summary>
    /// <param name="totals">The number of problems.</param>
    /// <param name="unlisted">The number of problems that are not listed.</param>
    /// <returns>The text.</returns>
    internal static string DescribeProblems(in BrokerIncidentTotals totals, long unlisted)
    {
        var summary = $"Since the start: {totals.ConnectionsDenied:N0} denied connections, {totals.ClientsReplaced:N0} replaced clients, "
            + $"{totals.MessagesDropped:N0} dropped messages, {totals.MessagesWithoutSubscriber:N0} messages without a subscriber.";
        return unlisted == 0 ? summary : $"{summary} The list is full, so {unlisted:N0} of them are only counted.";
    }

    /// <summary>Lists the MQTT 5 options of a subscription that differ from their defaults.</summary>
    /// <param name="filter">The subscription.</param>
    /// <returns>The options, separated by commas.</returns>
    internal static string DescribeOptions(MqttTopicFilter filter)
    {
        var text = new StringBuilder();
        Append(filter.NoLocal, "no local");
        Append(filter.RetainAsPublished, "retain as published");
        Append(filter.RetainHandling == MqttRetainHandling.SendAtSubscribeIfNewSubscriptionOnly, "retained messages only when new");
        Append(filter.RetainHandling == MqttRetainHandling.DoNotSendOnSubscribe, "no retained messages");
        return text.ToString();

        void Append(bool isSet, string name)
        {
            if (isSet)
            {
                _ = text.Append(text.Length == 0 ? string.Empty : ", ").Append(name);
            }
        }
    }

    /// <summary>Names an MQTT version.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The name.</returns>
    internal static string DescribeProtocol(MqttProtocolVersion version) => version switch
    {
        MqttProtocolVersion.V500 => "5.0",
        MqttProtocolVersion.V311 => "3.1.1",
        _ => "3.1",
    };

    /// <summary>Describes whether the client of a session is connected.</summary>
    /// <param name="session">The session.</param>
    /// <returns>The text.</returns>
    internal static string DescribeState(MqttSessionStatusProperties session) => session.DisconnectedTimestamp is { } disconnected
        ? $"Offline since {disconnected.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)}"
        : "Connected";

    /// <summary>Calculates a rate.</summary>
    /// <param name="count">The number of events.</param>
    /// <param name="seconds">The duration.</param>
    /// <returns>The events per second, or zero without a duration.</returns>
    private static double GetRate(long count, double seconds) => seconds > 0 ? count / seconds : 0;
}
