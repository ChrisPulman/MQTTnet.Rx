// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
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

/// <summary>Provides MQTT 5 request and response operations for resilient clients.</summary>
/// <remarks>
/// The operations use the internal client. A request therefore fails when the resilient client is offline, while a
/// responder subscribes after each connection.
/// </remarks>
public static class ResilientMqttRequestResponseExtensions
{
    /// <summary>Provides request and response operations for synchronous resilient MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservable<IResilientMqttClient> clients)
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

    /// <summary>Provides request and response operations for asynchronous resilient MQTT client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservableAsync<IResilientMqttClient> clients)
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

    /// <summary>Provides request and response operations for resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client.</param>
    extension(IResilientMqttClient client)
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options) =>
            client.InternalClient.Request(request, options);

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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttRespondResult> Respond(
            string topicFilter,
            Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            client.InternalClient.Respond(topicFilter, handler, qualityOfServiceLevel);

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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessage> ObserveRequest(MqttApplicationMessage request, MqttRequestOptions options) =>
            client.InternalClient.ObserveRequest(request, options);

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
            client.InternalClient.ObserveRespond(topicFilter, handler, qualityOfServiceLevel);
    }
}
