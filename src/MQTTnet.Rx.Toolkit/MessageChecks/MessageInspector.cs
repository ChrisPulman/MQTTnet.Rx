// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.MessageChecks;

/// <summary>Checks topics, payloads and retain flags. It compares each message with the earlier messages of its topic. Messages must be passed one at a time.</summary>
/// <param name="issues">Receives the findings.</param>
/// <param name="maximumTopics">The largest number of topics whose earlier messages are remembered.</param>
internal sealed class MessageInspector(IssueLog issues, int maximumTopics)
{
    /// <summary>The number of remembered topics used by the application.</summary>
    internal const int DefaultMaximumTopics = 20_000;

    /// <summary>The payload limit used until the user changes it.</summary>
    internal const int DefaultPayloadLimit = 128 * BytesPerKilobyte;

    /// <summary>The number of bytes in one kilobyte.</summary>
    internal const int BytesPerKilobyte = 1024;

    /// <summary>The number of times a payload must exceed the average size of its topic.</summary>
    private const int UnusualFactor = 10;

    /// <summary>Selects the checks of the client library.</summary>
    private static readonly TopicDiagnosticsOptions Options = new() { IncludeConventions = true };

    /// <summary>The last topic levels that usually carry commands.</summary>
    private static readonly HashSet<string> CommandLevels =
        [with(StringComparer.OrdinalIgnoreCase), "set", "cmd", "cmnd", "command", "commands", "request", "trigger", "reset", "reboot", "restart"];

    /// <summary>Stores the earlier messages by topic.</summary>
    private readonly Dictionary<string, TopicProfile> _profiles = [with(StringComparer.Ordinal)];

    /// <summary>Stores the first spelling of each topic.</summary>
    private readonly Dictionary<string, string> _spellings = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Gets or sets the largest expected payload in bytes. It can be changed from any thread.</summary>
    internal int PayloadLimit
    {
        get => Volatile.Read(ref field);
        set => Volatile.Write(ref field, value);
    } = DefaultPayloadLimit;

    /// <summary>Checks a message.</summary>
    /// <param name="observed">The message.</param>
    internal void Inspect(ObservedMessage observed)
    {
        var message = observed.Message;
        var isDeclarationBroken = false;
        foreach (var issue in TopicDiagnostics.Find(message, Options))
        {
            isDeclarationBroken |= issue.Kind == TopicIssueKind.InvalidPayload;
            issues.Add(observed, issue.Kind.ToIssueKind(), issue.Detail);
        }

        var profile = GetProfile(message.Topic);
        if (profile.OtherSpelling is { } other)
        {
            issues.Add(observed, IssueKind.LetterCase, $"{other} is also in use. MQTT treats both as different topics.");
        }

        CheckRetain(observed, profile);
        if (message.PayloadBytes == 0)
        {
            return;
        }

        CheckSize(observed, profile);
        if (isDeclarationBroken)
        {
            return;
        }

        if (FindFormatProblem(message, profile) is not { } problem)
        {
            profile.Add(message);
            return;
        }

        issues.Add(observed, problem.Kind, problem.Detail);
    }

    /// <summary>Checks whether the payload has the format of the topic.</summary>
    /// <param name="message">The message.</param>
    /// <param name="profile">The earlier messages of the topic. A message with a problem is not remembered, so that it does not hide the next one.</param>
    /// <returns>The failed check, or null.</returns>
    private static (IssueKind Kind, string Detail)? FindFormatProblem(ReceivedMqttMessage message, TopicProfile profile)
    {
        if (message.DetectedFormat == PayloadFormat.Json)
        {
            return null;
        }

        if (message.DetectedFormat == PayloadFormat.Hex)
        {
            var isTextType = message.ContentType?.StartsWith("text/", StringComparison.OrdinalIgnoreCase) == true;
            if (!isTextType && !profile.IsUsuallyText)
            {
                return null;
            }

            var problem = PayloadInspector.IsStrictUtf8(message.RawPayload) ? "The payload contains control characters." : "The payload is not valid UTF-8.";
            return (IssueKind.InvalidText, $"{problem} {(isTextType ? "The content type declares text." : "The earlier messages of this topic were text.")}");
        }

        // Text in square brackets is common in log messages, so only a brace announces JSON.
        if (message.Payload.AsSpan().TrimStart().StartsWith('{'))
        {
            return (IssueKind.InvalidJson, "The payload starts like a JSON object, but it is incomplete or invalid.");
        }

        return profile.IsUsuallyJson ? (IssueKind.InvalidJson, "The earlier messages of this topic were JSON.") : null;
    }

    /// <summary>Checks the use of the retain flag.</summary>
    /// <param name="observed">The message.</param>
    /// <param name="profile">The earlier messages of the topic.</param>
    private void CheckRetain(ObservedMessage observed, TopicProfile profile)
    {
        var message = observed.Message;
        if (message.Retain)
        {
            if (message.PayloadBytes == 0)
            {
                issues.Add(observed, IssueKind.ClearedRetained, "An empty retained message deletes the value that the broker keeps for new subscribers.");
            }
            else if (CommandLevels.Contains(message.Topic[(message.Topic.LastIndexOf('/') + 1)..]))
            {
                issues.Add(observed, IssueKind.RetainedCommand, "A device receives a retained command again each time it subscribes.");
            }
        }

        // Only the broker sees the original flag. A client usually receives new messages without it.
        if (observed.Origin != MessageOrigin.Broker)
        {
            return;
        }

        if (message.Retain)
        {
            profile.HasRetainedValue = message.PayloadBytes != 0;
        }
        else if (profile.HasRetainedValue)
        {
            issues.Add(observed, IssueKind.OutdatedRetained, "The topic has a retained value, but this message was sent without the retain flag. New subscribers get the old value.");
        }
    }

    /// <summary>Checks the payload size.</summary>
    /// <param name="observed">The message.</param>
    /// <param name="profile">The earlier messages of the topic.</param>
    private void CheckSize(ObservedMessage observed, TopicProfile profile)
    {
        var size = observed.Message.PayloadBytes;
        var limit = PayloadLimit;
        if (size > limit)
        {
            issues.Add(
                observed,
                IssueKind.LargePayload,
                string.Create(CultureInfo.CurrentCulture, $"{size:N0} bytes are more than the limit of {limit / BytesPerKilobyte:N0} KB."));
        }
        else if (size > BytesPerKilobyte && profile.AverageSize > 0 && size > profile.AverageSize * UnusualFactor)
        {
            issues.Add(
                observed,
                IssueKind.LargePayload,
                string.Create(CultureInfo.CurrentCulture, $"{size:N0} bytes are {size / profile.AverageSize:N0} times the usual size of this topic."));
        }
    }

    /// <summary>Gets the earlier messages of a topic.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The remembered topic, or an empty one when no more topics can be remembered.</returns>
    private TopicProfile GetProfile(string topic)
    {
        if (_profiles.TryGetValue(topic, out var profile))
        {
            return profile;
        }

        if (_profiles.Count >= maximumTopics)
        {
            return new(null);
        }

        var isNew = _spellings.TryAdd(topic, topic);
        profile = new(isNew ? null : _spellings[topic]);
        _profiles.Add(topic, profile);
        return profile;
    }
}
