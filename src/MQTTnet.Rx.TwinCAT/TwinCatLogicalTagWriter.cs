// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;

#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Provides internal bridge operations for deterministic driver integration.</summary>
internal static class TwinCatLogicalTagWriter
{
    /// <summary>Writes logical tags and raises failed result records as observable errors.</summary>
    /// <param name="tags">The configured logical-tag client.</param>
    /// <param name="values">The logical-tag values to write.</param>
    /// <param name="cancellationToken">A token that cancels the write operation.</param>
    /// <returns>The logical-tag write results.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>!result.Succeeded</c>.</exception>
    internal static async Task<IReadOnlyList<TagOperationResult<LogicalTagValue>>> WriteLogicalTagsAsync(
        TwinCatLogicalTagClient tags,
        IReadOnlyCollection<LogicalTagValue> values,
        CancellationToken cancellationToken)
    {
        var results = await tags.WriteManyAsync(values, cancellationToken).ConfigureAwait(false);
        foreach (var result in results)
        {
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(result.Error);
            }
        }

        return results;
    }
}
