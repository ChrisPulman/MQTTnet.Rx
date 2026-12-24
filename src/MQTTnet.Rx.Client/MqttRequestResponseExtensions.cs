// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides MQTT 5 request and response operations based on response topics and correlation data.</summary>
/// <remarks>
/// A responder stays subscribed across reconnects and stops when its subscription is disposed. It then unsubscribes from
/// its topic filter, so do not use the same filter for another subscription of the same client.
/// Do not wait for a response inside a message handler of the same client, because MQTTnet delivers the response only
/// after the handler has returned.
/// A request on a client sequence is published once for each client that the sequence emits. A sequence with automatic
/// reconnection emits its client again after each connection, so take only the first client when a request must not be repeated.
/// </remarks>
public static class MqttRequestResponseExtensions
{
    /// <summary>Provides request and response operations for MQTT clients.</summary>
    /// <param name="client">The MQTT client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Publishes a request and emits its response.</summary>
        /// <param name="request">The request message.</param>
        /// <returns>The response message, or a <see cref="TimeoutException"/> when none arrives in time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request) =>
            client.Request(request, MqttRequestOptions.Default);

        /// <summary>Publishes a request and emits its response.</summary>
        /// <param name="request">The request message.</param>
        /// <param name="options">The request options.</param>
        /// <returns>The response message, or a <see cref="TimeoutException"/> when none arrives in time.</returns>
        public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options)
        {
            ThrowIfRequestInvalid(client, request, options);
            return Signal.FromAsync(
                cancellationToken => MqttRequestExchange.SendAsync(client, request, options, cancellationToken));
        }

        /// <summary>Answers the requests that arrive on a topic filter.</summary>
        /// <param name="topicFilter">The filter of the request topics.</param>
        /// <param name="handler">Creates the response for a request. Its topic and correlation data are replaced.</param>
        /// <returns>The outcome of each request. A failed request does not end the sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttRespondResult> Respond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler) =>
            client.Respond(topicFilter, handler, MqttQualityOfServiceLevel.AtLeastOnce);

        /// <summary>Answers the requests that arrive on a topic filter.</summary>
        /// <param name="topicFilter">The filter of the request topics.</param>
        /// <param name="handler">Creates the response for a request. Its topic and correlation data are replaced.</param>
        /// <param name="qualityOfServiceLevel">The highest quality of service of received requests.</param>
        /// <returns>The outcome of each request. A failed request does not end the sequence.</returns>
        /// <remarks>Requests are handled concurrently. Messages without a response topic are ignored.</remarks>
        public IObservable<MqttRespondResult> Respond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(handler);
            MqttTopicValidator.ThrowIfInvalidSubscribe(topicFilter);
            var filter = new MqttTopicFilter { Topic = topicFilter, QualityOfServiceLevel = qualityOfServiceLevel };
            return Signal.Create<MqttRespondResult>(observer => new MqttResponder(client, filter, handler, observer));
        }

        /// <summary>Publishes a request and emits its response asynchronously.</summary>
        /// <param name="request">The request message.</param>
        /// <returns>The response message, or a <see cref="TimeoutException"/> when none arrives in time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessage> ObserveRequest(MqttApplicationMessage request) =>
            client.ObserveRequest(request, MqttRequestOptions.Default);

        /// <summary>Publishes a request and emits its response asynchronously.</summary>
        /// <param name="request">The request message.</param>
        /// <param name="options">The request options.</param>
        /// <returns>The response message, or a <see cref="TimeoutException"/> when none arrives in time.</returns>
        public IObservableAsync<MqttApplicationMessage> ObserveRequest(
            MqttApplicationMessage request,
            MqttRequestOptions options)
        {
            ThrowIfRequestInvalid(client, request, options);
            return CreateObservable.FromAsyncTask(
                cancellationToken => MqttRequestExchange.SendAsync(client, request, options, cancellationToken));
        }

        /// <summary>Answers the requests that arrive on a topic filter asynchronously.</summary>
        /// <param name="topicFilter">The filter of the request topics.</param>
        /// <param name="handler">Creates the response for a request. Its topic and correlation data are replaced.</param>
        /// <returns>The outcome of each request. A failed request does not end the sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttRespondResult> ObserveRespond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler) =>
            client.ObserveRespond(topicFilter, handler, MqttQualityOfServiceLevel.AtLeastOnce);

        /// <summary>Answers the requests that arrive on a topic filter asynchronously.</summary>
        /// <param name="topicFilter">The filter of the request topics.</param>
        /// <param name="handler">Creates the response for a request. Its topic and correlation data are replaced.</param>
        /// <param name="qualityOfServiceLevel">The highest quality of service of received requests.</param>
        /// <returns>The outcome of each request. A failed request does not end the sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttRespondResult> ObserveRespond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            client.Respond(topicFilter, handler, qualityOfServiceLevel).ToSignal();
    }

    /// <summary>Provides request and response operations for synchronous MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservable<IMqttClient> clients)
    {
        /// <summary>Publishes a request and emits its response.</summary>
        /// <param name="request">The request message.</param>
        /// <returns>The response message, or a <see cref="TimeoutException"/> when none arrives in time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request) =>
            clients.Request(request, MqttRequestOptions.Default);

        /// <summary>Publishes a request and emits its response.</summary>
        /// <param name="request">The request message.</param>
        /// <param name="options">The request options.</param>
        /// <returns>The response message, or a <see cref="TimeoutException"/> when none arrives in time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options) =>
            clients.SelectMany(client => client.Request(request, options));

        /// <summary>Answers the requests that arrive on a topic filter.</summary>
        /// <param name="topicFilter">The filter of the request topics.</param>
        /// <param name="handler">Creates the response for a request. Its topic and correlation data are replaced.</param>
        /// <returns>The outcome of each request. A failed request does not end the sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttRespondResult> Respond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler) =>
            clients.Respond(topicFilter, handler, MqttQualityOfServiceLevel.AtLeastOnce);

        /// <summary>Answers the requests that arrive on a topic filter.</summary>
        /// <param name="topicFilter">The filter of the request topics.</param>
        /// <param name="handler">Creates the response for a request. Its topic and correlation data are replaced.</param>
        /// <param name="qualityOfServiceLevel">The highest quality of service of received requests.</param>
        /// <returns>The outcome of each request. A failed request does not end the sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttRespondResult> Respond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            MqttClientSequences.FollowClient(
                clients,
                client => client.Respond(topicFilter, handler, qualityOfServiceLevel));
    }

    /// <summary>Provides request and response operations for asynchronous MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Publishes a request and emits its response.</summary>
        /// <param name="request">The request message.</param>
        /// <returns>The response message, or a <see cref="TimeoutException"/> when none arrives in time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessage> Request(MqttApplicationMessage request) =>
            clients.Request(request, MqttRequestOptions.Default);

        /// <summary>Publishes a request and emits its response.</summary>
        /// <param name="request">The request message.</param>
        /// <param name="options">The request options.</param>
        /// <returns>The response message, or a <see cref="TimeoutException"/> when none arrives in time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options) =>
            clients.SelectMany(client => client.ObserveRequest(request, options));

        /// <summary>Answers the requests that arrive on a topic filter.</summary>
        /// <param name="topicFilter">The filter of the request topics.</param>
        /// <param name="handler">Creates the response for a request. Its topic and correlation data are replaced.</param>
        /// <returns>The outcome of each request. A failed request does not end the sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttRespondResult> Respond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler) =>
            clients.Respond(topicFilter, handler, MqttQualityOfServiceLevel.AtLeastOnce);

        /// <summary>Answers the requests that arrive on a topic filter.</summary>
        /// <param name="topicFilter">The filter of the request topics.</param>
        /// <param name="handler">Creates the response for a request. Its topic and correlation data are replaced.</param>
        /// <param name="qualityOfServiceLevel">The highest quality of service of received requests.</param>
        /// <returns>The outcome of each request. A failed request does not end the sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttRespondResult> Respond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            clients.ToObservable().Respond(topicFilter, handler, qualityOfServiceLevel).ToSignal();
    }

    /// <summary>Validates the arguments of a request.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="request">The request message.</param>
    /// <param name="options">The request options.</param>
    /// <exception cref="MqttProtocolViolationException">The response topic is empty or has wildcards.</exception>
    private static void ThrowIfRequestInvalid(
        IMqttClient client,
        MqttApplicationMessage request,
        MqttRequestOptions options)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
        MqttTopicValidator.ThrowIfInvalid(options.ResponseTopic ?? options.ResponseTopicPrefix);
    }
}
