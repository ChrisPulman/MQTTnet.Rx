// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.ABPlc.Reactive;
#else
namespace MQTTnet.Rx.ABPlc;
#endif

/// <summary>Provides internal bridge operations for deterministic driver integration.</summary>
internal static class ABPlcBulkPayloadFormatter
{
    /// <summary>Formats a logical-tag value.</summary>
    /// <param name="value">The logical-tag value.</param>
    /// <returns>The formatted logical-tag value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string FormatLogicalTagValue(LogicalTagValue value) => string.Concat(Convert.ToString(value.Value, System.Globalization.CultureInfo.InvariantCulture));
}
