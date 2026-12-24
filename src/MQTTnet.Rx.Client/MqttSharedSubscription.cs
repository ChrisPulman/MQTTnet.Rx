// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Builds and reads the topic filters of MQTT 5 shared subscriptions.</summary>
public static class MqttSharedSubscription
{
    /// <summary>The prefix of a shared subscription filter.</summary>
    private const string Prefix = "$share/";

    /// <summary>The characters that a group name must not contain.</summary>
    private const string ReservedCharacters = "/+#";

    /// <summary>Creates the filter with which a client joins a group.</summary>
    /// <param name="group">The group name.</param>
    /// <param name="topicFilter">The topic filter of the group.</param>
    /// <returns>The filter in the form <c>$share/{group}/{topicFilter}</c>.</returns>
    /// <exception cref="ArgumentException">The topic filter is empty, or the group name is empty or contains <c>/</c>, <c>+</c> or <c>#</c>.</exception>
    public static string Create(string group, string topicFilter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(group);
        ArgumentException.ThrowIfNullOrWhiteSpace(topicFilter);
        return group.AsSpan().ContainsAny(ReservedCharacters)
            ? throw new ArgumentException("The group name of a shared subscription must not contain '/', '+' or '#'.", nameof(group))
            : $"{Prefix}{group}/{topicFilter}";
    }

    /// <summary>Splits the filter of a shared subscription into its parts.</summary>
    /// <param name="filter">The subscription filter.</param>
    /// <param name="group">The group name, or an empty string when the filter is not a shared subscription.</param>
    /// <param name="topicFilter">The topic filter that received topics match. It equals <paramref name="filter"/> when that is not a shared subscription.</param>
    /// <returns><see langword="true"/> when the filter is a valid shared subscription.</returns>
    public static bool TryParse(string filter, out string group, out string topicFilter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        group = string.Empty;
        topicFilter = filter;
        if (!filter.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var groupEnd = filter.IndexOf('/', Prefix.Length);
        if (groupEnd <= Prefix.Length || groupEnd == filter.Length - 1)
        {
            return false;
        }

        var name = filter[Prefix.Length..groupEnd];
        if (name.AsSpan().ContainsAny(ReservedCharacters))
        {
            return false;
        }

        group = name;
        topicFilter = filter[(groupEnd + 1)..];
        return true;
    }
}
