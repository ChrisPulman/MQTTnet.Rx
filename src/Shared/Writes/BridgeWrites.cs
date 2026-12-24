// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using MessageObserver = System.Reactive.Observer;
#else
using MessageObserver = ReactiveUI.Primitives.Advanced.Witness;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Bridges.Reactive;
#else
namespace MQTTnet.Rx.Bridges;
#endif

/// <summary>Writes MQTT messages to a device and reports the messages that fail.</summary>
internal static class BridgeWrites
{
    /// <summary>Writes each MQTT message to a device and reports the messages that fail.</summary>
    /// <param name="errors">Receives the failures.</param>
    /// <param name="messages">The received messages.</param>
    /// <param name="write">Writes one message to the device.</param>
    /// <returns>A disposable that ends the subscription.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IDisposable Subscribe(
        BridgeErrorReporter errors,
        IObservable<MqttApplicationMessageReceivedEventArgs> messages,
        Action<MqttApplicationMessageReceivedEventArgs> write) =>
        messages.Subscribe(MessageObserver.Create<MqttApplicationMessageReceivedEventArgs>(
            message =>
            {
                try
                {
                    write(message);
                }
                catch (Exception error)
                {
                    errors.Report(error);
                }
            },
            errors.Report));
}
