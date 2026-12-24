// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>One entry of a selection list.</summary>
/// <typeparam name="T">The type of the selected value.</typeparam>
/// <param name="Name">The text shown to the user.</param>
/// <param name="Value">The value, or null when the entry selects everything.</param>
internal sealed record Choice<T>(string Name, T? Value)
    where T : struct
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override string ToString() => Name;
}
