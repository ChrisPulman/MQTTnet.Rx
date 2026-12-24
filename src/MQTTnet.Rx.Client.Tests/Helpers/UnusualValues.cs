// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Creates values that the bridges cannot represent in every payload format.</summary>
public static class UnusualValues
{
    /// <summary>Creates a value that has no text.</summary>
    /// <returns>The value.</returns>
    public static IFormattable CreateTextless()
    {
        var value = Substitute.For<IFormattable>();
        _ = value.ToString(Arg.Any<string?>(), Arg.Any<IFormatProvider?>()).Returns((string)null!);
        return value;
    }

    /// <summary>Creates an array that has no JSON form.</summary>
    /// <returns>The array.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Array CreateGrid() => Array.CreateInstance(typeof(double), 1, 1);
}
