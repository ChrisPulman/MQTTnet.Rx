// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Bridges.Reactive;
#else
namespace MQTTnet.Rx.Bridges;
#endif

/// <summary>Creates MQTT messages from device values.</summary>
internal static class BridgeMessages
{
    /// <summary>Formats each device value. A value that cannot be formatted is traced and skipped.</summary>
    /// <typeparam name="TValue">The device value type.</typeparam>
    /// <typeparam name="TPayload">The payload type.</typeparam>
    /// <param name="values">The device values.</param>
    /// <param name="topic">The topic of every message.</param>
    /// <param name="payloadFormatter">Formats a device value.</param>
    /// <returns>The messages.</returns>
    /// <remarks>
    /// A failure must not end the subscription to the device, because the values that arrive before the next attempt would be
    /// lost.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<(string Topic, TPayload Payload)> Create<TValue, TPayload>(
        IObservable<TValue> values,
        string topic,
        Func<TValue, TPayload> payloadFormatter) =>
        values
            .Select(value =>
            {
                try
                {
                    return (Formatted: true, Payload: payloadFormatter(value));
                }
                catch (Exception error)
                {
                    new BridgeErrorReporter(null).Report(error);
                    return (Formatted: false, Payload: default(TPayload)!);
                }
            })
            .Where(static result => result.Formatted)
            .Select(result => (topic, result.Payload));
}
