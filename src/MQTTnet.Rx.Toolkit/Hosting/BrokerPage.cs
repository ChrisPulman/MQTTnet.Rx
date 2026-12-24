// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Holds the first entries of a list that match a filter.</summary>
/// <typeparam name="T">The entry type.</typeparam>
/// <param name="Items">The entries.</param>
/// <param name="Matches">The number of entries that match the filter.</param>
/// <param name="Total">The number of entries without the filter.</param>
internal sealed record BrokerPage<T>(IReadOnlyList<T> Items, int Matches, int Total)
{
    /// <summary>The number of entries that a page can hold.</summary>
    internal const int Maximum = 1_000;

    /// <summary>Gets a page without entries.</summary>
    internal static BrokerPage<T> Empty { get; } = new([], 0, 0);

    /// <summary>Gets an explanation of the missing entries, or an empty string when the page is complete.</summary>
    internal string Note => (Matches > Items.Count, Matches < Total) switch
    {
        (true, _) => $"Shows the first {Items.Count:N0} of {Matches:N0} entries. Enter a filter to find the others.",
        (_, true) => $"{Matches:N0} of {Total:N0} entries match the filter.",
        _ => string.Empty,
    };

    /// <summary>Creates a page.</summary>
    /// <typeparam name="TSource">The source type.</typeparam>
    /// <param name="sources">The complete list.</param>
    /// <param name="matches">Applies the filter.</param>
    /// <param name="describe">Creates an entry.</param>
    /// <returns>The page.</returns>
    internal static BrokerPage<T> Create<TSource>(IReadOnlyCollection<TSource> sources, Func<TSource, bool> matches, Func<TSource, T> describe)
    {
        List<T> items = [];
        var count = 0;
        foreach (var source in sources)
        {
            if (!matches(source))
            {
                continue;
            }

            count++;
            if (items.Count < Maximum)
            {
                items.Add(describe(source));
            }
        }

        return new(items, count, sources.Count);
    }
}
