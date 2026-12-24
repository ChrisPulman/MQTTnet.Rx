// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Mitsubishi.Reactive;
#else
namespace MQTTnet.Rx.Mitsubishi;
#endif

/// <summary>Creates the MQTT messages of an observed logical tag.</summary>
internal static class MitsubishiBridgeMessages
{
    /// <summary>Pairs each formatted value with its topic and skips values that cannot be formatted.</summary>
    /// <param name="values">The observed values.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="payloadFormatter">Formats one value.</param>
    /// <returns>The messages to publish.</returns>
    /// <remarks>
    /// Tag observations replay their latest value to a new subscriber. A formatting failure therefore must not end the
    /// sequence, because the publisher would subscribe again and receive the same value.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<(string Topic, string Payload)> Create(
        IObservable<LogicalTagValue> values,
        string topic,
        Func<LogicalTagValue, string> payloadFormatter) =>
        values
            .Select(value =>
            {
                try
                {
                    return (Formatted: true, Payload: payloadFormatter(value));
                }
                catch (Exception error)
                {
                    MitsubishiBridgeDiagnostics.Report(null, MitsubishiBridgeDiagnostics.PublishFailure, error);
                    return (Formatted: false, Payload: string.Empty);
                }
            })
            .Where(static result => result.Formatted)
            .Select(result => (topic, result.Payload));
}
