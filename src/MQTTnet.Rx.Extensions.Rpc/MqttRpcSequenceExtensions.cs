// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
namespace MQTTnet.Rx.Extensions.Rpc;
#endif

/// <summary>Provides RPC requests for every client that a sequence emits.</summary>
public static class MqttRpcSequenceExtensions
{
    /// <summary>Provides RPC requests for a client sequence.</summary>
    /// <param name="clients">The sequence of connected clients.</param>
    extension(IObservable<IMqttClient> clients)
    {
        /// <summary>Executes one RPC request with every emitted client.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The binary request payload.</param>
        /// <returns>The response payloads.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<byte[]> ExecuteRpc(TimeSpan timeout, string methodName, byte[] payload) =>
            clients.ExecuteRpc(timeout, methodName, payload, MqttQualityOfServiceLevel.AtMostOnce);

        /// <summary>Executes one RPC request with every emitted client.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The binary request payload.</param>
        /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
        /// <returns>The response payloads.</returns>
        public IObservable<byte[]> ExecuteRpc(
            TimeSpan timeout,
            string methodName,
            byte[] payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(methodName);
            ArgumentNullException.ThrowIfNull(payload);
            return clients.SelectMany(client => Signal.FromAsync(cancellationToken => ExecuteAsync(
                client,
                timeout,
                methodName,
                payload,
                qualityOfServiceLevel,
                cancellationToken)));
        }
    }

    /// <summary>Provides RPC requests for a client sequence.</summary>
    /// <param name="clients">The asynchronous sequence of connected clients.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Executes one RPC request with every emitted client.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The binary request payload.</param>
        /// <returns>The response payloads.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<byte[]> ExecuteRpc(TimeSpan timeout, string methodName, byte[] payload) =>
            clients.ExecuteRpc(timeout, methodName, payload, MqttQualityOfServiceLevel.AtMostOnce);

        /// <summary>Executes one RPC request with every emitted client.</summary>
        /// <param name="timeout">The request timeout.</param>
        /// <param name="methodName">The RPC method name.</param>
        /// <param name="payload">The binary request payload.</param>
        /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
        /// <returns>The response payloads.</returns>
        public IObservableAsync<byte[]> ExecuteRpc(
            TimeSpan timeout,
            string methodName,
            byte[] payload,
            MqttQualityOfServiceLevel qualityOfServiceLevel)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(methodName);
            ArgumentNullException.ThrowIfNull(payload);
            return clients.SelectMany(client => RpcExecution.Observe(cancellationToken => ExecuteAsync(
                client,
                timeout,
                methodName,
                payload,
                qualityOfServiceLevel,
                cancellationToken)));
        }
    }

    /// <summary>Executes one request with an RPC client that exists only for the request.</summary>
    /// <param name="client">The connected client.</param>
    /// <param name="timeout">The request timeout.</param>
    /// <param name="methodName">The RPC method name.</param>
    /// <param name="payload">The binary request payload.</param>
    /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that produces the response payload.</returns>
    private static async Task<byte[]> ExecuteAsync(
        IMqttClient client,
        TimeSpan timeout,
        string methodName,
        byte[] payload,
        MqttQualityOfServiceLevel qualityOfServiceLevel,
        CancellationToken cancellationToken)
    {
        using var rpc = client.CreateRpcClient();
        return await RpcExecution.ExecuteAsync(
                rpc,
                timeout,
                methodName,
                payload,
                qualityOfServiceLevel,
                MqttRpcReactiveExtensions.EmptyParameters(),
                cancellationToken)
            .ConfigureAwait(false);
    }
}
