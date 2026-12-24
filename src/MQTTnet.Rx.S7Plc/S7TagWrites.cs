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
        if (plc.TagList[name] is not { } tag)
        {
            throw CreateUnknownTagError(name);
        }

        if (value is null)
        {
            throw new InvalidOperationException($"The payload has no value for tag '{name}'.");
        }

        if (typeof(T) != typeof(object) && tag.Type != typeof(T))
        {
            throw new InvalidOperationException($"Tag '{name}' has the type '{tag.Type}' and cannot take a value of the type '{typeof(T)}'.");
        }

        plc.Value(name, value);
    }

    /// <summary>Reports every tag of a batch that the PLC connection does not have.</summary>
    /// <param name="plc">The PLC connection.</param>
    /// <param name="names">The tag names.</param>
    /// <param name="errors">Receives the failures.</param>
    internal static void ReportUnknownTags(IRxS7 plc, IEnumerable<string> names, BridgeErrorReporter errors)
    {
        foreach (var name in names)
        {
            if (plc.TagList[name] is null)
            {
                errors.Report(CreateUnknownTagError(name));
            }
        }
    }

    /// <summary>Creates the failure of a write to a tag that does not exist.</summary>
    /// <param name="name">The tag name.</param>
    /// <returns>The failure.</returns>
    private static InvalidOperationException CreateUnknownTagError(string name) => new($"The PLC connection has no tag '{name}'.");
}
