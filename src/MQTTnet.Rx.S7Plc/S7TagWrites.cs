// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.S7Plc.Reactive;
#else
namespace MQTTnet.Rx.S7Plc;
#endif

/// <summary>Detects the tag writes that the S7 driver ignores without a failure.</summary>
internal static class S7TagWrites
{
    /// <summary>Writes one value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="plc">The PLC connection.</param>
    /// <param name="name">The tag name.</param>
    /// <param name="value">The value to write.</param>
    /// <exception cref="InvalidOperationException">The driver would ignore the write.</exception>
    internal static void Write<T>(IRxS7 plc, string name, T? value)
    {
        if (FindObstacle(plc, name, value) is { } obstacle)
        {
            throw obstacle;
        }

        plc.Value(name, value);
    }

    /// <summary>Reports the values of a batch that the driver ignored.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="plc">The PLC connection.</param>
    /// <param name="values">The values by tag name.</param>
    /// <param name="errors">Receives the failures.</param>
    internal static void ReportIgnored<T>(IRxS7 plc, IReadOnlyDictionary<string, T> values, BridgeErrorReporter errors)
    {
        if (!HasGaps(plc, values))
        {
            return;
        }

        foreach (var (name, value) in values)
        {
            if (FindObstacle(plc, name, value) is { } obstacle)
            {
                errors.Report(obstacle);
            }
        }
    }

    /// <summary>Determines whether a batch has an unknown tag or a missing value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="plc">The PLC connection.</param>
    /// <param name="values">The values by tag name.</param>
    /// <returns><see langword="true"/> when the driver writes the values one by one. Only then it does not convert them to the type of the tag.</returns>
    private static bool HasGaps<T>(IRxS7 plc, IReadOnlyDictionary<string, T> values)
    {
        foreach (var (name, value) in values)
        {
            if (value is null || plc.TagList[name] is null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Explains why the driver ignores the write of a single value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="plc">The PLC connection.</param>
    /// <param name="name">The tag name.</param>
    /// <param name="value">The value to write.</param>
    /// <returns>The failure to report, or <see langword="null"/> when the driver sends the value to the PLC.</returns>
    private static InvalidOperationException? FindObstacle<T>(IRxS7 plc, string name, T? value)
    {
        if (plc.TagList[name] is not { } tag)
        {
            return new($"The PLC connection has no tag '{name}'.");
        }

        if (value is null)
        {
            return new($"The payload has no value for tag '{name}'.");
        }

        return typeof(T) == typeof(object) || tag.Type == typeof(T)
            ? null
            : new($"Tag '{name}' has the type '{tag.Type}' and cannot take a value of the type '{typeof(T)}'.");
    }
}
