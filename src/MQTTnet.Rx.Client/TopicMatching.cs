// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Matches topics against subscription filters, including shared subscriptions.</summary>
internal static class TopicMatching
{
    /// <summary>The prefix of a shared subscription filter.</summary>
    private const string SharedPrefix = "$share/";

    /// <summary>The suffix that matches one more level and everything below it.</summary>
    private const string OpenLevelSuffix = "+/#";

    /// <summary>The length of the multi-level wildcard with its separator.</summary>
    private const int MultiLevelLength = 2;

    /// <summary>Determines whether a received topic belongs to a subscription filter.</summary>
    /// <param name="topic">The received topic.</param>
    /// <param name="filter">The subscription filter, with or without a shared-subscription prefix.</param>
    /// <returns><see langword="true"/> when the topic matches the filter.</returns>
    internal static bool IsMatch(string topic, string filter)
    {
        var topicFilter = GetTopicFilter(filter);

        // MQTTnet does not match a parent topic when a single-level wildcard precedes the multi-level wildcard.
        return IsExactMatch(topic, topicFilter)
            || (topicFilter.EndsWith(OpenLevelSuffix, StringComparison.Ordinal)
                && IsExactMatch(topic, topicFilter[..^MultiLevelLength]));
    }

    /// <summary>Removes the shared-subscription prefix from a filter.</summary>
    /// <param name="filter">The subscription filter.</param>
    /// <returns>The filter that received topics match.</returns>
    internal static string GetTopicFilter(string filter)
    {
        if (!filter.StartsWith(SharedPrefix, StringComparison.Ordinal))
        {
            return filter;
        }

        var groupEnd = filter.IndexOf('/', SharedPrefix.Length);
        return groupEnd < 0 ? filter : filter[(groupEnd + 1)..];
    }

    /// <summary>Compares a topic with one filter using MQTTnet rules.</summary>
    /// <param name="topic">The received topic.</param>
    /// <param name="filter">The filter without a shared-subscription prefix.</param>
    /// <returns><see langword="true"/> when MQTTnet reports a match.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static bool IsExactMatch(string topic, string filter) =>
        MqttTopicFilterComparer.Compare(topic, filter) == MqttTopicFilterCompareResult.IsMatch;
}
