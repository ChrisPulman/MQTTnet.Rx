// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using NSubstitute;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Runs a publishing bridge against an in-memory client and captures its first payload.</summary>
public static class BridgePayload
{
    /// <summary>The longest wait for a payload.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Publishes one value through a standard or resilient client.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <param name="publish">Starts the bridge with a standard client.</param>
    /// <param name="publishResilient">Starts the bridge with a resilient client.</param>
    /// <param name="emit">Emits the device value after the bridge has started.</param>
    /// <returns>The published payload.</returns>
    public static async Task<string> PublishAsync(
        bool resilient,
        Func<IObservable<IMqttClient>, IObservable<MqttClientPublishResult>> publish,
        Func<IObservable<IResilientMqttClient>, IObservable<ApplicationMessageProcessedEventArgs>> publishResilient,
        Action emit) =>
        (await PublishManyAsync(resilient, publish, publishResilient, emit, 1))[0];

    /// <summary>Publishes several values through a standard or resilient client.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <param name="publish">Starts the bridge with a standard client.</param>
    /// <param name="publishResilient">Starts the bridge with a resilient client.</param>
    /// <param name="emit">Emits the device values after the bridge has started.</param>
    /// <param name="count">The number of payloads to wait for.</param>
    /// <returns>The published payloads in order.</returns>
    public static async Task<IReadOnlyList<string>> PublishManyAsync(
        bool resilient,
        Func<IObservable<IMqttClient>, IObservable<MqttClientPublishResult>> publish,
        Func<IObservable<IResilientMqttClient>, IObservable<ApplicationMessageProcessedEventArgs>> publishResilient,
        Action emit,
        int count)
    {
        var payloads = new ValueRecorder<string>();
        using var standard = Substitute.For<IMqttClient>();
        using var queued = Substitute.For<IResilientMqttClient>();
        using var processed = new TestSignal<ApplicationMessageProcessedEventArgs>();
        _ = standard.IsConnected.Returns(true);
        _ = standard.PublishAsync(Arg.Any<MqttApplicationMessage>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            payloads.Add(call.Arg<MqttApplicationMessage>().ConvertPayloadToString() ?? string.Empty);
            return new MqttClientPublishResult(null, MqttClientPublishReasonCode.Success, null, []);
        });
        _ = queued.ApplicationMessageProcessed.Returns(processed);
        _ = queued.EnqueueAsync(Arg.Any<MqttApplicationMessage>()).Returns(call =>
        {
            payloads.Add(call.Arg<MqttApplicationMessage>().ConvertPayloadToString() ?? string.Empty);
            return Task.CompletedTask;
        });
        using var subscription = resilient
            ? publishResilient(Signal.Emit(queued)).Subscribe(static _ => { })
            : publish(Signal.Emit(standard)).Subscribe(static _ => { });

        emit();
        return await payloads.WaitForCountAsync(count, Timeout);
    }
}
