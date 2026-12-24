// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives.Disposables;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
using ObserverFactory = System.Reactive.Observer;
namespace MQTTnet.Rx.OmronPlc.Reactive;
#else
using ReactiveUI.Primitives.Signals;
using ObserverFactory = ReactiveUI.Primitives.Advanced.Witness;
namespace MQTTnet.Rx.OmronPlc;
#endif

/// <summary>Serializes asynchronous typed Omron writes without blocking MQTT message callbacks.</summary>
public static class OmronOrderedWriteExtensions
{
    /// <summary>Provides ordered asynchronous Omron writes for MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Queues MQTT payloads and awaits each native write before starting the next.</summary>
        /// <typeparam name="T">The registered tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tag">The registered destination tag.</param>
        /// <param name="plc">The native Omron driver.</param>
        /// <param name="payloadFactory">Converts each string payload to a tag value when its write begins.</param>
        /// <param name="onError">Receives source, parser, or native write failures.</param>
        /// <param name="cancellationToken">Cancels active and queued writes and the MQTT subscription.</param>
        /// <returns>The disposable lifetime of the ordered write bridge.</returns>
        /// <remarks>Disposal or cancellation removes the MQTT subscription, cancels the active write, and discards queued writes.
        /// A payload that cannot be parsed or written is reported and the next payload is processed. A source failure ends the bridge.</remarks>
        public IDisposable SubscribeOmronPlcTagOrdered<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc,
            Func<string, T> payloadFactory,
            Action<Exception> onError,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(client);

            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(plc);
            ArgumentNullException.ThrowIfNull(payloadFactory);
            ArgumentNullException.ThrowIfNull(onError);

            return SubscribeCore(client.SubscribeToNewMessages(topic, false), tag, plc, payloadFactory, onError, cancellationToken);
        }
    }

    /// <summary>Provides ordered asynchronous Omron writes for MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Queues MQTT payloads and awaits each native write before starting the next.</summary>
        /// <typeparam name="T">The registered tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tag">The registered destination tag.</param>
        /// <param name="plc">The native Omron driver.</param>
        /// <param name="payloadFactory">Converts each string payload to a tag value when its write begins.</param>
        /// <param name="onError">Receives source, parser, or native write failures.</param>
        /// <param name="cancellationToken">Cancels active and queued writes and the MQTT subscription.</param>
        /// <returns>The disposable lifetime of the ordered write bridge.</returns>
        /// <remarks>Disposal or cancellation removes the MQTT subscription, cancels the active write, and discards queued writes.
        /// A payload that cannot be parsed or written is reported and the next payload is processed. A source failure ends the bridge.</remarks>
        public IDisposable SubscribeOmronPlcTagOrdered<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc,
            Func<string, T> payloadFactory,
            Action<Exception> onError,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(client);

            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(plc);
            ArgumentNullException.ThrowIfNull(payloadFactory);
            ArgumentNullException.ThrowIfNull(onError);

            return SubscribeCore(client.SubscribeToNewMessages(topic, false), tag, plc, payloadFactory, onError, cancellationToken);
        }
    }

    /// <summary>Provides ordered asynchronous Omron writes for MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence.</param>
    extension(IObservableAsync<IMqttClient> client)
    {
        /// <summary>Queues MQTT payloads and awaits each native write before starting the next.</summary>
        /// <typeparam name="T">The registered tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tag">The registered destination tag.</param>
        /// <param name="plc">The native Omron driver.</param>
        /// <param name="payloadFactory">Converts each string payload to a tag value when its write begins.</param>
        /// <param name="onError">Receives source, parser, or native write failures.</param>
        /// <param name="cancellationToken">Cancels active and queued writes and the MQTT subscription.</param>
        /// <returns>The disposable lifetime of the ordered write bridge.</returns>
        /// <remarks>Disposal or cancellation removes the MQTT subscription, cancels the active write, and discards queued writes.
        /// A payload that cannot be parsed or written is reported and the next payload is processed. A source failure ends the bridge.</remarks>
        public IDisposable SubscribeOmronPlcTagOrdered<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc,
            Func<string, T> payloadFactory,
            Action<Exception> onError,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(client);

            return client.ToObservable()
                .SubscribeOmronPlcTagOrdered(topic, tag, plc, payloadFactory, onError, cancellationToken);
        }
    }

    /// <summary>Provides ordered asynchronous Omron writes for MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence.</param>
    extension(IObservableAsync<IResilientMqttClient> client)
    {
        /// <summary>Queues MQTT payloads and awaits each native write before starting the next.</summary>
        /// <typeparam name="T">The registered tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tag">The registered destination tag.</param>
        /// <param name="plc">The native Omron driver.</param>
        /// <param name="payloadFactory">Converts each string payload to a tag value when its write begins.</param>
        /// <param name="onError">Receives source, parser, or native write failures.</param>
        /// <param name="cancellationToken">Cancels active and queued writes and the MQTT subscription.</param>
        /// <returns>The disposable lifetime of the ordered write bridge.</returns>
        /// <remarks>Disposal or cancellation removes the MQTT subscription, cancels the active write, and discards queued writes.
        /// A payload that cannot be parsed or written is reported and the next payload is processed. A source failure ends the bridge.</remarks>
        public IDisposable SubscribeOmronPlcTagOrdered<T>(
            string topic,
            LogicalTagKey<T> tag,
            IOmronPlcRx plc,
            Func<string, T> payloadFactory,
            Action<Exception> onError,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(client);

            return client.ToObservable()
                .SubscribeOmronPlcTagOrdered(topic, tag, plc, payloadFactory, onError, cancellationToken);
        }
    }

    /// <summary>Composes cold native writes into one sequential subscription.</summary>
    /// <typeparam name="T">The tag value type.</typeparam>
    /// <param name="messages">The received MQTT messages.</param>
    /// <param name="tag">The registered destination tag.</param>
    /// <param name="plc">The native driver.</param>
    /// <param name="payloadFactory">The payload parser.</param>
    /// <param name="onError">Receives the source failure and every payload that was not written.</param>
    /// <param name="cancellationToken">The external cancellation token.</param>
    /// <returns>The combined subscription and cancellation registration.</returns>
    private static IDisposable SubscribeCore<T>(
        IObservable<MqttApplicationMessageReceivedEventArgs> messages,
        LogicalTagKey<T> tag,
        IOmronPlcRx plc,
        Func<string, T> payloadFactory,
        Action<Exception> onError,
        CancellationToken cancellationToken)
    {
        var subscription = messages
            .Select(message =>
            {
                var payload = message.ApplicationMessage.ConvertPayloadToString();
                return Signal.FromAsync(
                    async token =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            await plc.WriteValueAsync(tag, payloadFactory(payload), token).ConfigureAwait(false);
                        }
                        catch (Exception error) when (!token.IsCancellationRequested)
                        {
                            OmronBridgeDiagnostics.Report(onError, OmronBridgeDiagnostics.WriteFailure, error);
                        }

                        return true;
                    });
            })
            .Concat()
            .Subscribe(ObserverFactory.Create<bool>(
                static _ => { },
                error => OmronBridgeDiagnostics.Report(onError, OmronBridgeDiagnostics.SourceFailure, error)));
        var registration = cancellationToken.Register(subscription.Dispose);
        return MultipleDisposable.Create([subscription, registration]);
    }
}
