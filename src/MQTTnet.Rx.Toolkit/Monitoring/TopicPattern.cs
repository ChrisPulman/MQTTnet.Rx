// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Selects topics with an MQTT topic filter or with a part of the topic.</summary>
internal sealed class TopicPattern
{
    /// <summary>Stores the entered text.</summary>
    private readonly string _text;

    /// <summary>Stores whether the text is an MQTT topic filter.</summary>
    private readonly bool _isFilter;

    /// <summary>Initializes a new instance of the <see cref="TopicPattern"/> class.</summary>
    /// <param name="text">A topic filter such as <c>plant/+/state</c>, or a part of a topic when the text contains no wildcard.</param>
    internal TopicPattern(string text)
    {
        _text = text.Trim();
        _isFilter = _text.AsSpan().ContainsAny('#', '+');
        IsValid = !_isFilter || IsValidFilter(TopicMatching.GetTopicFilter(_text));
    }

    /// <summary>Gets the pattern that selects every topic.</summary>
    internal static TopicPattern Any { get; } = new(string.Empty);

    /// <summary>Gets a value indicating whether the wildcards are at places that MQTT allows. An invalid filter selects no topic.</summary>
    internal bool IsValid { get; }

    /// <summary>Creates the filter text for a topic and everything below it.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The filter text.</returns>
    internal static string ForBranch(string topic) => $"{topic}/#";

    /// <summary>Determines whether a topic is selected.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns><see langword="true"/> when the topic matches the filter or contains the text in any letter case.</returns>
    internal bool Matches(string topic) => _isFilter
        ? IsValid && TopicMatching.IsMatch(topic, _text)
        : topic.Contains(_text, StringComparison.OrdinalIgnoreCase);

    /// <summary>Checks the places of the wildcards.</summary>
    /// <param name="filter">The topic filter.</param>
    /// <returns><see langword="true"/> when each wildcard fills a level and the multi-level wildcard is the last one.</returns>
    private static bool IsValidFilter(string filter)
    {
        var levels = filter.Split('/');
        for (var index = 0; index < levels.Length; index++)
        {
            var level = levels[index];
            if ((level.Length > 1 && level.AsSpan().ContainsAny('#', '+')) || (level == "#" && index != levels.Length - 1))
            {
                return false;
            }
        }

        return true;
    }
}
