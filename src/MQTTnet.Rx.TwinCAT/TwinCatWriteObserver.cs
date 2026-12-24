// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Writes received MQTT payloads one by one and reports every payload that was not written.</summary>
/// <param name="write">Converts and writes one payload.</param>
/// <param name="onError">Receives failures, or <see langword="null"/> to write them to the trace listeners.</param>
internal sealed class TwinCatWriteObserver(Action<string> write, Action<Exception>? onError) : IObserver<MqttApplicationMessageReceivedEventArgs>
{
    /// <inheritdoc/>
    public void OnCompleted()
    {
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void OnError(Exception error) =>
        TwinCatBridgeDiagnostics.Report(onError, TwinCatBridgeDiagnostics.SourceFailure, error);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void OnNext(MqttApplicationMessageReceivedEventArgs value) =>
        TwinCatBridgeDiagnostics.Guard(
            onError,
            TwinCatBridgeDiagnostics.WriteFailure,
            () => write(value.ApplicationMessage.ConvertPayloadToString()));
}
