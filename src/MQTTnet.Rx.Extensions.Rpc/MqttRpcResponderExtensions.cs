// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using ReactiveUI.Primitives.Disposables;

#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
namespace MQTTnet.Rx.Extensions.Rpc;
#endif

/// <summary>Answers MQTT RPC requests.</summary>
public static class MqttRpcResponderExtensions
{
    /// <summary>The characters that a method name cannot contain, because it is one topic level.</summary>
    private static readonly SearchValues<char> InvalidMethodNameCharacters = SearchValues.Create("/+#");

    /// <summary>Provides RPC responders for an MQTT client.</summary>
    /// <param name="client">The connected client that receives requests and sends responses.</param>
    extension(IMqttClient client)
    {
        /// <summary>Answers the requests of an RPC method while the sequence is subscribed.</summary>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="handler">Creates the response payload of a request.</param>
        /// <returns>A cold sequence that emits every handled request.</returns>
        /// <remarks>
        /// Requests are handled one after the other. A failed handler is reported in the emitted value and does not end
        /// the sequence. A client that reconnects with a clean session must be subscribed again.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttRpcHandledRequest> HandleRpc(
            string methodName,
            Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler) =>
            client.HandleRpc(methodName, handler, MqttQualityOfServiceLevel.AtMostOnce);

        /// <summary>Answers the requests of an RPC method while the sequence is subscribed.</summary>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="handler">Creates the response payload of a request.</param>
        /// <param name="qualityOfServiceLevel">The quality of service of the subscription and the responses.</param>
        /// <returns>A cold sequence that emits every handled request.</returns>
        /// <remarks>
        /// Requests are handled one after the other. A failed handler is reported in the emitted value and does not end
        /// the sequence. A client that reconnects with a clean session must be subscribed again.
        /// </remarks>
        public IObservable<MqttRpcHandledRequest> HandleRpc(
            string methodName,
            Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ValidateResponder(client, methodName, handler);
            return Signal.Create<MqttRpcHandledRequest>(async (observer, cancellationToken) =>
            {
                var responder = new MqttRpcResponder(client, methodName, handler, qualityOfServiceLevel);
                var subscription = await responder.SubscribeAsync(cancellationToken).ConfigureAwait(false);
                var serving = Signal.FromAsyncEnumerable(new RepeatedReads<MqttRpcHandledRequest>(responder.HandleNextAsync)).Subscribe(observer);
                return new MultipleDisposable(serving, subscription);
            });
        }

        /// <summary>Answers the requests of an RPC method while the asynchronous sequence is subscribed.</summary>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="handler">Creates the response payload of a request.</param>
        /// <returns>A cold asynchronous sequence that emits every handled request.</returns>
        /// <remarks>
        /// Subscribing completes when the broker accepted the subscription. Requests are handled one after the other. A
        /// failed handler is reported in the emitted value and does not end the sequence.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttRpcHandledRequest> ObserveHandleRpc(
            string methodName,
            Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler) =>
            client.ObserveHandleRpc(methodName, handler, MqttQualityOfServiceLevel.AtMostOnce);

        /// <summary>Answers the requests of an RPC method while the asynchronous sequence is subscribed.</summary>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="handler">Creates the response payload of a request.</param>
        /// <param name="qualityOfServiceLevel">The quality of service of the subscription and the responses.</param>
        /// <returns>A cold asynchronous sequence that emits every handled request.</returns>
        /// <remarks>
        /// Subscribing completes when the broker accepted the subscription. Requests are handled one after the other. A
        /// failed handler is reported in the emitted value and does not end the sequence.
        /// </remarks>
        public IObservableAsync<MqttRpcHandledRequest> ObserveHandleRpc(
            string methodName,
            Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ValidateResponder(client, methodName, handler);
            return SignalAsync.Create<MqttRpcHandledRequest>(async (observer, cancellationToken) =>
            {
                var responder = new MqttRpcResponder(client, methodName, handler, qualityOfServiceLevel);
                var subscription = await responder.SubscribeAsync(cancellationToken).ConfigureAwait(false);
                var serving = await SignalAsync.FromAsyncEnumerable(new RepeatedReads<MqttRpcHandledRequest>(responder.HandleNextAsync))
                    .SubscribeAsync(observer, cancellationToken)
                    .ConfigureAwait(false);
                return new MultipleDisposableAsync(serving, subscription);
            });
        }
    }

    /// <summary>Checks the arguments of a responder.</summary>
    /// <param name="client">The client.</param>
    /// <param name="methodName">The RPC method name.</param>
    /// <param name="handler">The request handler.</param>
    /// <exception cref="ArgumentException"><paramref name="methodName"/> is empty or is not one topic level.</exception>
    private static void ValidateResponder(
        IMqttClient client,
        string methodName,
        Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrEmpty(methodName);
        ArgumentNullException.ThrowIfNull(handler);
        if (methodName.AsSpan().ContainsAny(InvalidMethodNameCharacters))
        {
            throw new ArgumentException("The method name cannot contain /, + or #.", nameof(methodName));
        }
    }
}
