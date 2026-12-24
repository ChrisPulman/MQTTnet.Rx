// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Packets;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Compares the settings that a client requested with the answer of the broker.</summary>
internal static class NegotiatedSession
{
    /// <summary>The text for a value that applies unchanged.</summary>
    private const string AsRequested = "As requested";

    /// <summary>The text for a feature that the broker offers.</summary>
    private const string Available = "Available";

    /// <summary>The text for a value without a limit.</summary>
    private const string NoLimit = "No limit";

    /// <summary>The text for a value that is not part of the packet.</summary>
    private const string NotStated = "Not stated";

    /// <summary>Compares every setting.</summary>
    /// <param name="attempt">The answered connection request.</param>
    /// <returns>The settings. A refused request has only the settings that explain the refusal.</returns>
    internal static IReadOnlyList<NegotiatedValue> Compare(ConnectAttempt attempt)
    {
        var options = attempt.Options;
        var result = attempt.Result;
        List<NegotiatedValue> values = [CompareAnswer(options, result)];
        if (result.ResultCode == MqttClientConnectResultCode.Success)
        {
            values.Add(CompareClientIdentifier(options, result));
            values.Add(CompareSession(options, result));
            if (options.ProtocolVersion == MqttProtocolVersion.V500)
            {
                values.Add(CompareExpiry(options, result));
                values.Add(CompareKeepAlive(options, result));
                AddLimits(values, options, result);
                AddFeatures(values, result);
            }
            else
            {
                values.Add(new("Keep alive", FormatKeepAlive(options.KeepAlivePeriod), AsRequested, string.Empty, false));
                values.Add(new("Limits", string.Empty, NotStated, "Only brokers with MQTT 5 announce their limits and features.", false));
            }
        }

        AddOptional(values, options, result);
        return values;
    }

    /// <summary>Lists the replaced and restricted settings in one line.</summary>
    /// <param name="values">The compared settings.</param>
    /// <returns>The text, or an empty text when the broker accepts every value.</returns>
    internal static string DescribeDifferences(IReadOnlyList<NegotiatedValue> values)
    {
        List<string> texts = [];
        foreach (var value in values)
        {
            if (value.IsDifferent)
            {
                texts.Add($"{value.Name}: {value.Broker}");
            }
        }

        return string.Join("; ", texts);
    }

    /// <summary>Adds the features that a broker can switch off.</summary>
    /// <param name="values">Receives the settings.</param>
    /// <param name="result">The answer.</param>
    private static void AddFeatures(List<NegotiatedValue> values, MqttClientConnectResult result)
    {
        var isLimited = result.MaximumQoS < MqttQualityOfServiceLevel.ExactlyOnce;
        values.Add(new(
            "Maximum QoS",
            string.Empty,
            ((int)result.MaximumQoS).ToString(CultureInfo.InvariantCulture),
            isLimited ? "The broker ends the connection when a message has a higher quality of service." : string.Empty,
            isLimited));
        values.Add(CreateFeature("Retained messages", result.RetainAvailable, "The broker ends the connection when a message has the retain flag."));
        values.Add(CreateFeature("Wildcard filters", result.WildcardSubscriptionAvailable, "The broker refuses topic filters with + or #."));
        values.Add(CreateFeature("Shared subscriptions", result.SharedSubscriptionAvailable, "The broker refuses topic filters that begin with $share."));
        values.Add(CreateFeature("Subscription identifiers", result.SubscriptionIdentifiersAvailable, "The broker refuses subscriptions with an identifier."));
    }

    /// <summary>Adds the limits that each side states for the packets it receives.</summary>
    /// <param name="values">Receives the settings.</param>
    /// <param name="options">The request.</param>
    /// <param name="result">The answer.</param>
    private static void AddLimits(List<NegotiatedValue> values, MqttClientOptions options, MqttClientConnectResult result)
    {
        var receiveMaximum = result.ReceiveMaximum.GetValueOrDefault();
        var maximumPacketSize = result.MaximumPacketSize.GetValueOrDefault();
        values.Add(new(
            "Receive maximum",
            FormatLimit(options.ReceiveMaximum, string.Empty),
            FormatLimit(receiveMaximum, string.Empty),
            "The number of unacknowledged messages with QoS 1 or 2 that each side accepts.",
            receiveMaximum is not (0 or ushort.MaxValue)));
        values.Add(new(
            "Maximum packet size",
            FormatLimit(options.MaximumPacketSize, " bytes"),
            FormatLimit(maximumPacketSize, " bytes"),
            "The largest packet that each side accepts.",
            maximumPacketSize != 0));
        values.Add(new(
            "Topic alias maximum",
            FormatNumber(options.TopicAliasMaximum),
            FormatNumber(result.TopicAliasMaximum),
            "The highest topic alias that each side accepts. 0 means none.",
            false));
    }

    /// <summary>Adds the settings that only some connections use.</summary>
    /// <param name="values">Receives the settings.</param>
    /// <param name="options">The request.</param>
    /// <param name="result">The answer.</param>
    private static void AddOptional(List<NegotiatedValue> values, MqttClientOptions options, MqttClientConnectResult result)
    {
        if (!string.IsNullOrEmpty(options.AuthenticationMethod) || !string.IsNullOrEmpty(result.AuthenticationMethod))
        {
            values.Add(new(
                "Authentication method",
                options.AuthenticationMethod ?? string.Empty,
                result.AuthenticationMethod ?? NotStated,
                string.Empty,
                !string.Equals(options.AuthenticationMethod, result.AuthenticationMethod, StringComparison.Ordinal)));
        }

        if (options.RequestResponseInformation)
        {
            var isMissing = string.IsNullOrEmpty(result.ResponseInformation);
            values.Add(new("Response information", "Requested", isMissing ? NotStated : result.ResponseInformation!, string.Empty, isMissing));
        }

        if (!string.IsNullOrEmpty(result.ServerReference))
        {
            values.Add(new("Other broker", string.Empty, result.ServerReference, "The broker asks the client to use this address.", true));
        }

        // The list hides values whose name announces a secret.
        var properties = new PacketFieldList();
        properties.Add("User property", result.UserProperties);
        foreach (var property in properties.Fields)
        {
            values.Add(new(property.Name, string.Empty, property.Value, string.Empty, false));
        }
    }

    /// <summary>Compares the request with the result code.</summary>
    /// <param name="options">The request.</param>
    /// <param name="result">The answer.</param>
    /// <returns>The setting.</returns>
    private static NegotiatedValue CompareAnswer(MqttClientOptions options, MqttClientConnectResult result)
    {
        var isAccepted = result.ResultCode == MqttClientConnectResultCode.Success;
        var version = options.ProtocolVersion switch
        {
            MqttProtocolVersion.V310 => "MQTT 3.1",
            MqttProtocolVersion.V311 => "MQTT 3.1.1",
            _ => "MQTT 5.0",
        };
        return new(
            "Connection",
            version,
            isAccepted ? "Accepted" : result.ResultCode.ToString(),
            isAccepted ? result.ReasonString ?? string.Empty : MqttReasonDescriber.Describe(result.ResultCode, result.ReasonString, []),
            !isAccepted);
    }

    /// <summary>Compares the client identifiers.</summary>
    /// <param name="options">The request.</param>
    /// <param name="result">The answer.</param>
    /// <returns>The setting.</returns>
    private static NegotiatedValue CompareClientIdentifier(MqttClientOptions options, MqttClientConnectResult result)
    {
        var requested = string.IsNullOrEmpty(options.ClientId) ? "None" : options.ClientId;
        return string.IsNullOrEmpty(result.AssignedClientIdentifier)
            ? new("Client identifier", requested, AsRequested, string.Empty, false)
            : new("Client identifier", requested, result.AssignedClientIdentifier, "The broker assigned this identifier.", true);
    }

    /// <summary>Compares the time for which the broker keeps the session after a disconnect.</summary>
    /// <param name="options">The request.</param>
    /// <param name="result">The answer.</param>
    /// <returns>The setting.</returns>
    private static NegotiatedValue CompareExpiry(MqttClientOptions options, MqttClientConnectResult result)
    {
        const string name = "Session expiry";
        var requested = FormatExpiry(options.SessionExpiryInterval);
        var granted = result.SessionExpiryInterval.GetValueOrDefault();
        if (granted == options.SessionExpiryInterval)
        {
            return new(name, requested, AsRequested, string.Empty, false);
        }

        // MQTTnet reports 0 both for an answer of 0 and for a missing answer.
        return granted == 0
            ? new(name, requested, "0 s or not stated", "Without an answer, the requested time applies. The CONNACK packet in the Packets tab shows the answer.", false)
            : new(name, requested, FormatExpiry(granted), "The broker keeps the session for this time.", true);
    }

    /// <summary>Compares the keep-alive periods.</summary>
    /// <param name="options">The request.</param>
    /// <param name="result">The answer.</param>
    /// <returns>The setting.</returns>
    private static NegotiatedValue CompareKeepAlive(MqttClientOptions options, MqttClientConnectResult result)
    {
        const string name = "Keep alive";
        var requested = options.KeepAlivePeriod;
        var granted = TimeSpan.FromSeconds(result.ServerKeepAlive);
        var client = FormatKeepAlive(requested);
        if (granted == TimeSpan.Zero || granted == requested)
        {
            return new(name, client, AsRequested, string.Empty, false);
        }

        // MQTTnet reports the period of the broker, but keeps sending PINGREQ in the requested period.
        var isShorter = requested == TimeSpan.Zero || granted < requested;
        var note = isShorter
            ? $"The broker ends a connection without packets after 1.5 times this period, but the client still uses its own value. Request {FormatKeepAlive(granted)} or less."
            : "The broker accepts longer pauses than requested.";
        return new(name, client, FormatKeepAlive(granted), note, true);
    }

    /// <summary>Compares the requested session with the session of the broker.</summary>
    /// <param name="options">The request.</param>
    /// <param name="result">The answer.</param>
    /// <returns>The setting.</returns>
    private static NegotiatedValue CompareSession(MqttClientOptions options, MqttClientConnectResult result)
    {
        var note = (options.CleanSession, result.IsSessionPresent) switch
        {
            (false, false) => "The broker had no stored session. Earlier subscriptions and queued messages do not exist.",
            (true, true) => "The broker resumed a session although a new one was requested.",
            _ => string.Empty,
        };
        return new("Session", FormatSession(!options.CleanSession), FormatSession(result.IsSessionPresent), note, note.Length != 0);
    }

    /// <summary>Creates the setting of a feature.</summary>
    /// <param name="name">The name.</param>
    /// <param name="isAvailable">Whether the broker offers the feature.</param>
    /// <param name="consequence">The consequence of a missing feature.</param>
    /// <returns>The setting.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static NegotiatedValue CreateFeature(string name, bool isAvailable, string consequence) =>
        new(name, string.Empty, isAvailable ? Available : "Not available", isAvailable ? string.Empty : consequence, !isAvailable);

    /// <summary>Formats the time for which a session is kept.</summary>
    /// <param name="seconds">The time in seconds.</param>
    /// <returns>The text.</returns>
    private static string FormatExpiry(uint seconds) => seconds switch
    {
        0 => "Ends on disconnect",
        uint.MaxValue => "Never expires",
        _ => $"{FormatNumber(seconds)} s",
    };

    /// <summary>Formats a keep-alive period.</summary>
    /// <param name="period">The period.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatKeepAlive(TimeSpan period) => period == TimeSpan.Zero ? "Switched off" : $"{FormatNumber((long)period.TotalSeconds)} s";

    /// <summary>Formats a limit.</summary>
    /// <param name="value">The limit, or zero when none is stated.</param>
    /// <param name="unit">The unit, with a leading space when it has one.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatLimit(long value, string unit) => value == 0 ? NoLimit : FormatNumber(value) + unit;

    /// <summary>Formats a number.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatNumber(long value) => value.ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>Formats the kind of a session.</summary>
    /// <param name="isResumed">Whether the session continues.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatSession(bool isResumed) => isResumed ? "Continue" : "New";
}
