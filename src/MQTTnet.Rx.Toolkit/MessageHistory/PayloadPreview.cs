// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Creates the short payload text for tables and the topic tree.</summary>
internal static class PayloadPreview
{
    /// <summary>The largest number of payload characters. Longer text makes a table slow.</summary>
    internal const int MaximumLength = 200;

    /// <summary>Marks a shortened payload.</summary>
    private const char Ellipsis = '…';

    /// <summary>Creates a single line from the start of a payload.</summary>
    /// <param name="payload">The payload text.</param>
    /// <returns>The short text.</returns>
    internal static string Create(string payload)
    {
        Span<char> text = stackalloc char[MaximumLength + 1];
        var length = Math.Min(payload.Length, MaximumLength);
        for (var index = 0; index < length; index++)
        {
            text[index] = char.IsControl(payload[index]) ? ' ' : payload[index];
        }

        if (payload.Length > MaximumLength)
        {
            // A character of two parts must not be cut in the middle.
            length = char.IsHighSurrogate(text[length - 1]) ? length - 1 : length;
            text[length] = Ellipsis;
            length++;
        }

        return new(text[..length]);
    }
}
