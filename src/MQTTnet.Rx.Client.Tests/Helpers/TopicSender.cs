// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Delivers messages to subscriptions of an in-memory standard or resilient client.</summary>
/// <param name="resilient">Whether messages arrive through the resilient client.</param>
[System.Diagnostics.DebuggerDisplay("TopicSender: {_raw.ApplicationMessageHandlerCount} standard handlers")]
public sealed class TopicSender(bool resilient) : IDisposable
{
    /// <summary>The standard client.</summary>
    private readonly MockMqttClient _raw = new();

    /// <summary>The resilient client.</summary>
    private readonly MockResilientMqttClient _resilient = new();

    /// <summary>Initializes a new instance of the <see cref="TopicSender"/> class.</summary>
    /// <param name="kind">Selects the client that delivers the messages.</param>
    public TopicSender(BridgeClientKind kind)
        : this(kind is BridgeClientKind.Resilient or BridgeClientKind.AsynchronousResilient)
    {
    }

    /// <summary>Gets the standard client sequence.</summary>
    public IObservable<IMqttClient> Raw => Signal.Emit<IMqttClient>(_raw);

    /// <summary>Gets the resilient client sequence.</summary>
    public IObservable<IResilientMqttClient> Resilient => Signal.Emit<IResilientMqttClient>(_resilient);

    /// <summary>Gets the standard client in an asynchronous sequence.</summary>
    public IObservableAsync<IMqttClient> AsynchronousRaw => SignalAsync.Return<IMqttClient>(_raw);

    /// <summary>Gets the resilient client in an asynchronous sequence.</summary>
    public IObservableAsync<IResilientMqttClient> AsynchronousResilient => SignalAsync.Return<IResilientMqttClient>(_resilient);

    /// <summary>Observes a topic through the selected client.</summary>
    /// <param name="topic">The topic to observe.</param>
    /// <returns>The received messages.</returns>
    public IObservable<MqttApplicationMessageReceivedEventArgs> Messages(string topic) =>
        resilient ? Resilient.SubscribeToTopic(topic) : Raw.SubscribeToTopic(topic);

    /// <summary>Delivers a number to the selected client.</summary>
    /// <param name="topic">The message topic.</param>
    /// <param name="value">The number to send.</param>
    /// <returns>A task that completes when the client has handled the message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task SendAsync(string topic, int value) => SendAsync(topic, value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Delivers a text payload to the selected client.</summary>
    /// <param name="topic">The message topic.</param>
    /// <param name="payload">The payload to send.</param>
    /// <returns>A task that completes when the client has handled the message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task SendAsync(string topic, string payload) => resilient
        ? _resilient.SimulateMessageReceivedAsync(topic, payload)
        : _raw.SimulateMessageReceivedAsync(topic, payload);

    /// <inheritdoc/>
    public void Dispose()
    {
        _raw.Dispose();
        _resilient.Dispose();
    }
}
