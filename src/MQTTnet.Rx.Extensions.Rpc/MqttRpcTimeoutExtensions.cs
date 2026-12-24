// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Exceptions;
using MQTTnet.Extensions.Rpc;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
namespace MQTTnet.Rx.Extensions.Rpc;
#endif

/// <summary>Provides asynchronous RPC operations that end after a timeout.</summary>
/// <remarks>
/// A request without a response in time ends with a <see cref="MqttCommunicationTimedOutException"/>.
/// </remarks>
public static class MqttRpcTimeoutExtensions
{
    /// <summary>Provides asynchronous RPC operations that end after a timeout.</summary>
    /// <param name="client">The MQTT RPC client.</param>
    extension(IMqttRpcClient client)
    {
        /// <summary>Executes an RPC request that ends after a timeout.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The binary request payload.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<byte[]> ObserveExecute(TimeSpan timeout, string methodName, byte[] payload) =>
            client.ObserveExecute(
                timeout,
                methodName,
                payload,
                MqttQualityOfServiceLevel.AtMostOnce,
                MqttRpcReactiveExtensions.EmptyParameters());

        /// <summary>Executes an RPC request that ends after a timeout.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The binary request payload.</param>
        /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<byte[]> ObserveExecute(
            TimeSpan timeout,
            string methodName,
            byte[] payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            client.ObserveExecute(
                timeout,
                methodName,
                payload,
                qualityOfServiceLevel,
                MqttRpcReactiveExtensions.EmptyParameters());

        /// <summary>Executes an RPC request that ends after a timeout.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The binary request payload.</param>
        /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
        /// <param name="parameters">The topic generation parameters.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        public IObservableAsync<byte[]> ObserveExecute(
            TimeSpan timeout,
            string methodName,
            byte[] payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel,
            IDictionary<string, object> parameters)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(methodName);
            ArgumentNullException.ThrowIfNull(payload);
            ArgumentNullException.ThrowIfNull(parameters);
            return RpcExecution.Observe(cancellationToken => RpcExecution.ExecuteAsync(
                client,
                timeout,
                methodName,
                payload,
                qualityOfServiceLevel,
                parameters,
                cancellationToken));
        }

        /// <summary>Executes an RPC request that ends after a timeout.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The UTF-8 request payload.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<byte[]> ObserveExecute(TimeSpan timeout, string methodName, string payload) =>
            client.ObserveExecute(
                timeout,
                methodName,
                payload,
                MqttQualityOfServiceLevel.AtMostOnce,
                MqttRpcReactiveExtensions.EmptyParameters());

        /// <summary>Executes an RPC request that ends after a timeout.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The UTF-8 request payload.</param>
        /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<byte[]> ObserveExecute(
            TimeSpan timeout,
            string methodName,
            string payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            client.ObserveExecute(
                timeout,
                methodName,
                payload,
                qualityOfServiceLevel,
                MqttRpcReactiveExtensions.EmptyParameters());

        /// <summary>Executes an RPC request that ends after a timeout.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The UTF-8 request payload.</param>
        /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
        /// <param name="parameters">The topic generation parameters.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        public IObservableAsync<byte[]> ObserveExecute(
            TimeSpan timeout,
            string methodName,
            string payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel,
            IDictionary<string, object> parameters)
        {
            ArgumentNullException.ThrowIfNull(payload);
            return client.ObserveExecute(
                timeout,
                methodName,
                Encoding.UTF8.GetBytes(payload),
                qualityOfServiceLevel,
                parameters);
        }

        /// <summary>Executes an RPC request that ends after a timeout and decodes the response payload as UTF-8.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The UTF-8 request payload.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<string> ObserveExecuteString(TimeSpan timeout, string methodName, string payload) =>
            client.ObserveExecuteString(
                timeout,
                methodName,
                payload,
                MqttQualityOfServiceLevel.AtMostOnce,
                MqttRpcReactiveExtensions.EmptyParameters());

        /// <summary>Executes an RPC request that ends after a timeout and decodes the response payload as UTF-8.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The UTF-8 request payload.</param>
        /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<string> ObserveExecuteString(
            TimeSpan timeout,
            string methodName,
            string payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel) =>
            client.ObserveExecuteString(
                timeout,
                methodName,
                payload,
                qualityOfServiceLevel,
                MqttRpcReactiveExtensions.EmptyParameters());

        /// <summary>Executes an RPC request that ends after a timeout and decodes the response payload as UTF-8.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The UTF-8 request payload.</param>
        /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
        /// <param name="parameters">The topic generation parameters.</param>
        /// <returns>A cold asynchronous observable that emits the response payload.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<string> ObserveExecuteString(
            TimeSpan timeout,
            string methodName,
            string payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel,
            IDictionary<string, object> parameters) =>
            client.ObserveExecute(timeout, methodName, payload, qualityOfServiceLevel, parameters)
                .Select(Encoding.UTF8.GetString);
    }
}
