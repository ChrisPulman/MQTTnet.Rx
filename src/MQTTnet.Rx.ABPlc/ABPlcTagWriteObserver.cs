// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.ABPlc.Reactive;
#else
namespace MQTTnet.Rx.ABPlc;
#endif

/// <summary>Writes MQTT payloads to one Allen-Bradley tag in the order in which they were received.</summary>
/// <typeparam name="T">The PLC tag value type.</typeparam>
/// <param name="variable">The PLC variable.</param>
/// <param name="plc">The PLC connection.</param>
/// <param name="payloadFactory">Converts an MQTT payload into a PLC tag value.</param>
/// <param name="onError">Receives each failure, or null to trace it.</param>
/// <remarks>
/// The writes do not use the value setter of the driver, because it ignores an unknown variable and the status of the write, and
/// writes nothing while a write of several variables is active.
/// </remarks>
internal sealed class ABPlcTagWriteObserver<T>(
    string variable,
    IABPlcRx plc,
    Func<string, T> payloadFactory,
    Action<Exception>? onError) : ABPlcBulkMqttExtensions.OrderedWriteObserver<T>(onError)
{
    /// <summary>Starts to write the received messages.</summary>
    /// <param name="messages">The received messages.</param>
    /// <returns>This observer, which ends the subscription when it is disposed.</returns>
    internal IDisposable SubscribeTo(IObservable<MqttApplicationMessageReceivedEventArgs> messages)
    {
        Attach(messages.Subscribe(this));
        return this;
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected override T Parse(string payload) => payloadFactory(payload);

    /// <inheritdoc/>
    protected override async Task WriteAsync(T value, CancellationToken cancellationToken)
    {
        var result = await plc.WriteValueAsync(variable, value, -1, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"The write to variable '{variable}' failed: {result.Error}");
        }
    }
}
