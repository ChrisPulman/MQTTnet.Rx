// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Represents one value of a selection list with the text shown to the user.</summary>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="Text">The displayed text.</param>
/// <param name="Value">The value.</param>
internal sealed record SelectorItem<T>(string Text, T Value)
{
    /// <summary>Returns the displayed text.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Text;
}
