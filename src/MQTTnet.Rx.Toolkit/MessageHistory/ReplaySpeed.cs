// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>A replay speed offered to the user.</summary>
/// <param name="Name">The text shown to the user.</param>
/// <param name="Factor">Multiplies the original speed. Infinity publishes without pauses.</param>
internal sealed record ReplaySpeed(string Name, double Factor)
{
    /// <summary>The factor of the slowest speed.</summary>
    private const double Slowest = 0.1;

    /// <summary>The factor of half the original speed.</summary>
    private const double Half = 0.5;

    /// <summary>The factor of twice the original speed.</summary>
    private const double Double = 2;

    /// <summary>The factor of ten times the original speed.</summary>
    private const double TenTimes = 10;

    /// <summary>The factor of a hundred times the original speed.</summary>
    private const double HundredTimes = 100;

    /// <summary>Gets every speed.</summary>
    internal static IReadOnlyList<ReplaySpeed> All =>
    [
        new("0.1 x", Slowest),
        new("0.5 x", Half),
        Original,
        new("2 x", Double),
        new("10 x", TenTimes),
        new("100 x", HundredTimes),
        new("Without pauses", double.PositiveInfinity),
    ];

    /// <summary>Gets the speed of the original traffic.</summary>
    internal static ReplaySpeed Original { get; } = new("Original speed", 1);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override string ToString() => Name;
}
