// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
using IoT.Driver.S7PlcRx.Reactive.Advanced;
using IoT.Driver.S7PlcRx.Reactive.PlcTypes;
#else
using IoT.Driver.S7PlcRx.Advanced;
using IoT.Driver.S7PlcRx.PlcTypes;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.S7Plc.Reactive;
#else
namespace MQTTnet.Rx.S7Plc;
#endif

/// <summary>Observes S7 variables as snapshots of their latest values.</summary>
internal static class S7BatchValues
{
    /// <summary>Observes variables and emits a new snapshot for every changed value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="plc">The S7 PLC connection.</param>
    /// <param name="typeWitness">A value used to infer <typeparamref name="T"/>.</param>
    /// <param name="variables">The variables to observe.</param>
    /// <returns>The latest value of each variable that has one.</returns>
    internal static IObservable<IReadOnlyDictionary<string, T?>> Observe<T>(IRxS7 plc, T typeWitness, string[] variables)
    {
        // This call adds the missing variables and starts to poll them. The returned sequence is not used because it
        // modifies the snapshot that it compares with, and so skips every second change.
        _ = AdvancedExtensions.ObserveBatch(plc, typeWitness, variables);

        IReadOnlyDictionary<string, T?> none = new Dictionary<string, T?>();
        return plc.ObserveAll
            .Where(tag => tag is not null && Array.IndexOf(variables, tag.Name) >= 0 && HasValueOf<T>(tag))
            .Scan((Values: none, Changed: false), static (last, tag) => Update(last.Values, tag!.Name!, (T?)tag.Value))
            .Where(static snapshot => snapshot.Changed)
            .Select(static snapshot => snapshot.Values);
    }

    /// <summary>Checks that a tag holds a value of the observed type.</summary>
    /// <typeparam name="T">The value type. Every value has the type <see cref="object"/>.</typeparam>
    /// <param name="tag">The tag to check.</param>
    /// <returns><see langword="true"/> when the value can be converted to <typeparamref name="T"/>.</returns>
    private static bool HasValueOf<T>(Tag tag) =>
        typeof(T) == typeof(object) || (tag.Type == typeof(T) && tag.Value?.GetType() == typeof(T));

    /// <summary>Applies one value to a snapshot.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="values">The last snapshot, which stays unchanged.</param>
    /// <param name="name">The variable name.</param>
    /// <param name="value">The observed value.</param>
    /// <returns>The current snapshot and whether it differs from the last one.</returns>
    private static (IReadOnlyDictionary<string, T?> Values, bool Changed) Update<T>(
        IReadOnlyDictionary<string, T?> values,
        string name,
        T? value) =>
        values.TryGetValue(name, out var last) && EqualityComparer<T?>.Default.Equals(last, value)
            ? (values, false)
            : (new Dictionary<string, T?>(values) { [name] = value }, true);
}
