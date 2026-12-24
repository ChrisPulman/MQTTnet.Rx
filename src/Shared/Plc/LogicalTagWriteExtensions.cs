// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Bridges.Reactive;
#else
namespace MQTTnet.Rx.Bridges;
#endif

/// <summary>Reports logical-tag writes that a PLC driver returns as failed results.</summary>
internal static class LogicalTagWriteExtensions
{
    /// <summary>Provides logical-tag write reporting.</summary>
    /// <param name="errors">Receives the failures.</param>
    extension(BridgeErrorReporter errors)
    {
        /// <summary>Reports every logical tag that was not written.</summary>
        /// <param name="values">The requested values.</param>
        /// <param name="results">The write results in the order of the requested values.</param>
        internal void ReportFailedWrites(
            IReadOnlyCollection<LogicalTagValue> values,
            IReadOnlyList<TagOperationResult<LogicalTagValue>> results)
        {
            var index = 0;
            foreach (var value in values)
            {
                var result = results[index];
                index++;
                if (result.Succeeded)
                {
                    continue;
                }

                errors.Report(new InvalidOperationException($"The write to logical tag '{value.TagName}' failed: {result.Error}"));
            }
        }
    }
}
