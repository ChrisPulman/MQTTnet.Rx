// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Extensions.Rpc;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
namespace MQTTnet.Rx.Extensions.Rpc;
#endif

/// <summary>Runs RPC requests.</summary>
internal static class RpcExecution
{
    /// <summary>Executes an RPC request with a timeout.</summary>
    /// <param name="client">The MQTT RPC client.</param>
    /// <param name="timeout">The request timeout.</param>
    /// <param name="methodName">The RPC method name.</param>
    /// <param name="payload">The binary request payload.</param>
    /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
    /// <param name="parameters">The topic generation parameters.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that produces the binary response payload.</returns>
    /// <exception cref="MqttCommunicationTimedOutException">No response arrived within <paramref name="timeout"/>.</exception>
    internal static async Task<byte[]> ExecuteAsync(
        IMqttRpcClient client,
        TimeSpan timeout,
        string methodName,
        byte[] payload,
        MqttQualityOfServiceLevel qualityOfServiceLevel,
        IDictionary<string, object> parameters,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            return await ExecuteAsync(
                    client,
                    methodName,
                    payload,
                    qualityOfServiceLevel,
                    parameters,
                    timeoutSource.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
            when (timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new MqttCommunicationTimedOutException(exception);
        }
    }

    /// <summary>Executes an RPC request and ends as soon as it is cancelled.</summary>
    /// <param name="client">The MQTT RPC client.</param>
    /// <param name="methodName">The RPC method name.</param>
    /// <param name="payload">The binary request payload.</param>
    /// <param name="qualityOfServiceLevel">The MQTT quality of service level.</param>
    /// <param name="parameters">The topic generation parameters.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that produces the binary response payload.</returns>
    /// <remarks>
    /// The RPC client of MQTTnet ends a cancelled request only after the broker confirmed that the response topic is
    /// unsubscribed. This confirmation can take until the client timeout, so the request finishes in the background.
    /// </remarks>
    internal static Task<byte[]> ExecuteAsync(
        IMqttRpcClient client,
        string methodName,
        byte[] payload,
        MqttQualityOfServiceLevel qualityOfServiceLevel,
        IDictionary<string, object> parameters,
        CancellationToken cancellationToken)
    {
        var request = client.ExecuteAsync(methodName, payload, qualityOfServiceLevel, parameters, cancellationToken);

        // Nobody waits for a request that ends after its cancellation, so its failure is read here.
        _ = request.ContinueWith(
            static completed => completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        return request.WaitAsync(cancellationToken);
    }

    /// <summary>Wraps a task result as a cold asynchronous observable operation.</summary>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="operation">The task factory.</param>
    /// <returns>A cold asynchronous observable operation.</returns>
    /// <remarks>Subscribing starts the operation without waiting for it, and disposing the subscription cancels it.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservableAsync<T> Observe<T>(Func<CancellationToken, Task<T>> operation) =>
        SignalAsync.FromAsync(cancellationToken => new ValueTask<T>(operation(cancellationToken)));
}
