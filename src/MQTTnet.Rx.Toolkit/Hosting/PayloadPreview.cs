// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Shows the start of a payload without decoding all of it.</summary>
internal static class PayloadPreview
{
    /// <summary>The number of bytes that are decoded.</summary>
    internal const int MaximumBytes = 200;

    /// <summary>The bits that identify a byte inside a UTF-8 character.</summary>
    private const int ContinuationMask = 0xC0;

    /// <summary>The value of the bits of a byte inside a UTF-8 character.</summary>
    private const int ContinuationMark = 0x80;

    /// <summary>Decodes the start of a payload.</summary>
    /// <param name="payload">The payload.</param>
    /// <returns>The text, or hexadecimal digits for binary data. A longer payload ends with an ellipsis.</returns>
    internal static string Create(ReadOnlySequence<byte> payload)
    {
        if (payload.Length <= MaximumBytes)
        {
            return PayloadInspector.Decode(payload.ToArray());
        }

        // The limit can be inside a character. The text then ends before that character.
        var start = payload.Slice(0, MaximumBytes + 1).ToArray();
        var length = MaximumBytes;
        while (length > 0 && (start[length] & ContinuationMask) == ContinuationMark)
        {
            length--;
        }

        return $"{PayloadInspector.Decode(start[..(length == 0 ? MaximumBytes : length)])}…";
    }
}
