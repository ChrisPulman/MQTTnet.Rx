// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using IoT.Driver.Core;
using MQTTnet.Packets;
#if REACTIVE_SHIM
using MQTTnet.Rx.ABPlc.Reactive;
using MQTTnet.Rx.Mitsubishi.Reactive;
using MQTTnet.Rx.OmronPlc.Reactive;
using MQTTnet.Rx.S7Plc.Reactive;
#else
using MQTTnet.Rx.ABPlc;
using MQTTnet.Rx.Mitsubishi;
using MQTTnet.Rx.OmronPlc;
using MQTTnet.Rx.S7Plc;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that a device write never blocks the disposal of its bridge.</summary>
public sealed class BridgeWriteDisposalTests
{
    /// <summary>The upper bound for a disposal that must not wait for the write.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>The upper bound for the error callback, which includes the disposal.</summary>
    private static readonly TimeSpan CallbackTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies another thread can dispose the bridge while the error callback waits for it.</summary>
    /// <param name="bridge">The write observer.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(nameof(ABPlcBulkMqttExtensions.ABPlcBulkWriteObserver))]
    [Arguments(nameof(ABPlcBulkMqttExtensions.ABLogicalTagBulkWriteObserver))]
    [Arguments(nameof(S7PlcBulkMqttExtensions.S7LogicalTagBulkWriteObserver))]
    [Arguments(nameof(OmronPlcBulkMqttExtensions.OmronLogicalTagBulkWriteObserver))]
    [Arguments(nameof(MitsubishiBulkMqttExtensions.MitsubishiBulkWriteObserver))]
    [Arguments(nameof(MitsubishiTagWriteObserver<>))]
    public async Task DisposalFromTheErrorCallback_DoesNotWaitForTheWriteAsync(string bridge)
    {
        IDisposable? observer = null;
        var disposed = new ValueRecorder<bool>();
        observer = CreateObserver(bridge, _ =>
        {
            var disposal = new Thread(() => observer?.Dispose()) { IsBackground = true };
            disposal.Start();
            disposed.Add(disposal.Join(Timeout));
        });
        using (observer)
        {
            var message = new MqttApplicationMessage { Topic = bridge };
            var received = new MqttApplicationMessageReceivedEventArgs(bridge, message, new MqttPublishPacket(), null);
            ((IObserver<MqttApplicationMessageReceivedEventArgs>)observer).OnNext(received);
            ((IObserver<MqttApplicationMessageReceivedEventArgs>)observer).OnNext(received);

            await Assert.That(await disposed.WaitForCountAsync(1, CallbackTimeout)).IsEquivalentTo([true]);
        }
    }

    /// <summary>Creates a write observer whose payload parser fails.</summary>
    /// <param name="bridge">The write observer.</param>
    /// <param name="onError">The error callback.</param>
    /// <returns>The observer. The failing parser prevents every use of the missing connection.</returns>
    private static IDisposable CreateObserver(string bridge, Action<Exception> onError) => bridge switch
    {
        nameof(ABPlcBulkMqttExtensions.ABPlcBulkWriteObserver) =>
            new ABPlcBulkMqttExtensions.ABPlcBulkWriteObserver(null!, Fail<IReadOnlyDictionary<string, object?>>, onError),
        nameof(ABPlcBulkMqttExtensions.ABLogicalTagBulkWriteObserver) =>
            new ABPlcBulkMqttExtensions.ABLogicalTagBulkWriteObserver(null!, Fail<IReadOnlyCollection<LogicalTagValue>>, onError),
        nameof(S7PlcBulkMqttExtensions.S7LogicalTagBulkWriteObserver) => new S7PlcBulkMqttExtensions.S7LogicalTagBulkWriteObserver(
            null!,
            Fail<IReadOnlyCollection<LogicalTagValue>>,
            onError,
            CancellationToken.None),
        nameof(OmronPlcBulkMqttExtensions.OmronLogicalTagBulkWriteObserver) => new OmronPlcBulkMqttExtensions.OmronLogicalTagBulkWriteObserver(
            null!,
            Fail<IReadOnlyCollection<LogicalTagValue>>,
            onError,
            CancellationToken.None),
        nameof(MitsubishiBulkMqttExtensions.MitsubishiBulkWriteObserver) => new MitsubishiBulkMqttExtensions.MitsubishiBulkWriteObserver(
            null!,
            Fail<IReadOnlyCollection<LogicalTagValue>>,
            onError,
            CancellationToken.None),
        _ => new MitsubishiTagWriteObserver<ushort>(new(bridge), null!, Fail<ushort>, onError, CancellationToken.None),
    };

    /// <summary>Rejects every payload.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="payload">The payload.</param>
    /// <returns>This method never returns.</returns>
    /// <exception cref="FormatException">Always thrown.</exception>
    private static T Fail<T>(string payload) => throw new FormatException($"The payload '{payload}' is not a value.");
}
