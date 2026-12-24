// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using MQTTnet.Exceptions;
using MQTTnet.Extensions.Rpc;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
using MQTTnet.Rx.Extensions.Rpc;
#endif
using NSubstitute;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies how unanswered RPC requests end.</summary>
public sealed class RpcTimeoutAndCancellationTests
{
    /// <summary>The method that no responder serves.</summary>
    private const string UnansweredMethod = "unanswered";

    /// <summary>The request payload.</summary>
    private const string Payload = "request";

    /// <summary>The timeout of an unanswered request.</summary>
    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>Verifies that an unanswered request reports the MQTTnet timeout exception.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Execute_ReportsTimeoutExceptionAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        using var rpc = broker.ProbeClient.CreateRpcClient();

        await Assert.That(async () => await rpc.Execute(ShortTimeout, UnansweredMethod, Payload)
                .FirstAsync(ServerTestSupport.Timeout))
            .Throws<MqttCommunicationTimedOutException>();
    }

    /// <summary>Verifies that a subscription is returned before the response and that disposing it cancels the request.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveExecute_ReturnsSubscriptionBeforeResponseAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        using var rpc = broker.ProbeClient.CreateRpcClient();

        var subscription = await rpc.ObserveExecute(UnansweredMethod, Payload)
            .SubscribeAsync(static (_, _) => ValueTask.CompletedTask, CancellationToken.None)
            .AsTask()
            .WaitAsync(ServerTestSupport.Timeout);
        await subscription.DisposeAsync().AsTask().WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(broker.ProbeClient.IsConnected).IsTrue();
    }

    /// <summary>Verifies that every asynchronous timeout overload forwards its request.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveExecute_ForwardsRequestWithTimeoutAsync()
    {
        const MqttQualityOfServiceLevel Quality = MqttQualityOfServiceLevel.AtLeastOnce;
        var binary = "request"u8.ToArray();
        var parameters = new Dictionary<string, object> { ["site"] = "north" };
        using var rpc = Substitute.For<IMqttRpcClient>();
        _ = rpc.ExecuteAsync(
                UnansweredMethod,
                Arg.Any<byte[]>(),
                Arg.Any<MqttQualityOfServiceLevel>(),
                Arg.Any<IDictionary<string, object>>(),
                Arg.Any<CancellationToken>())
            .Returns(static call => Task.FromResult(Encoding.UTF8.GetBytes($"{call.Arg<MqttQualityOfServiceLevel>()}:{call.Arg<IDictionary<string, object>>().Count}:{call.Arg<byte[]>().Length}")));
        var timeout = ServerTestSupport.Timeout;

        var responses = new[]
        {
            Encoding.UTF8.GetString(await rpc.ObserveExecute(timeout, UnansweredMethod, binary).FirstAsync(timeout)),
            Encoding.UTF8.GetString(await rpc.ObserveExecute(timeout, UnansweredMethod, Payload).FirstAsync(timeout)),
            await rpc.ObserveExecuteString(timeout, UnansweredMethod, Payload).FirstAsync(timeout),
            Encoding.UTF8.GetString(await rpc.ObserveExecute(timeout, UnansweredMethod, binary, Quality).FirstAsync(timeout)),
            Encoding.UTF8.GetString(await rpc.ObserveExecute(timeout, UnansweredMethod, Payload, Quality).FirstAsync(timeout)),
            await rpc.ObserveExecuteString(timeout, UnansweredMethod, Payload, Quality).FirstAsync(timeout),
            Encoding.UTF8.GetString(await rpc.ObserveExecute(timeout, UnansweredMethod, binary, Quality, parameters).FirstAsync(timeout)),
            Encoding.UTF8.GetString(await rpc.ObserveExecute(timeout, UnansweredMethod, Payload, Quality, parameters).FirstAsync(timeout)),
            await rpc.ObserveExecuteString(timeout, UnansweredMethod, Payload, Quality, parameters).FirstAsync(timeout),
        };

        const string WithoutOptions = "AtMostOnce:0:7";
        const string WithQuality = "AtLeastOnce:0:7";
        const string WithParameters = "AtLeastOnce:1:7";
        string[] expected =
        [
            WithoutOptions, WithoutOptions, WithoutOptions,
            WithQuality, WithQuality, WithQuality,
            WithParameters, WithParameters, WithParameters,
        ];
        await Assert.That(responses).IsEquivalentTo(expected);
    }

    /// <summary>Verifies that only an elapsed timeout is reported as a timeout.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Execute_KeepsOtherCancellationsAsync()
    {
        using var rpc = Substitute.For<IMqttRpcClient>();
        _ = rpc.ExecuteAsync(
                Arg.Any<string>(),
                Arg.Any<byte[]>(),
                Arg.Any<MqttQualityOfServiceLevel>(),
                Arg.Any<IDictionary<string, object>>(),
                Arg.Any<CancellationToken>())
            .Returns(static _ => Task.FromException<byte[]>(new OperationCanceledException()));

        await Assert.That(async () => await rpc.Execute(ServerTestSupport.Timeout, UnansweredMethod, Payload)
                .FirstAsync(ServerTestSupport.Timeout))
            .Throws<OperationCanceledException>();
    }

    /// <summary>Verifies that an unanswered asynchronous request completes with the MQTTnet timeout exception.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveExecute_CompletesWithTimeoutExceptionAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        using var rpc = broker.ProbeClient.CreateRpcClient();
        var completed = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var subscription = await rpc.ObserveExecuteString(ShortTimeout, UnansweredMethod, Payload).SubscribeAsync(
            static (_, _) => ValueTask.CompletedTask,
            static (_, _) => ValueTask.CompletedTask,
            result =>
            {
                _ = completed.TrySetResult(result);
                return ValueTask.CompletedTask;
            },
            CancellationToken.None);
        var result = await completed.Task.WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(result.Exception).IsTypeOf<MqttCommunicationTimedOutException>();
    }

    /// <summary>Verifies that a timeout and a disposal do not wait for a broker that ignores the final unsubscription.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task Execute_EndsWithoutUnsubscriptionResponseAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        using var rpc = broker.ProbeClient.CreateRpcClient();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        broker.Server.InterceptingUnsubscriptionAsync += _ => release.Task;
        try
        {
            await Assert.That(async () => await rpc.Execute(ShortTimeout, UnansweredMethod, Payload)
                    .FirstAsync(ServerTestSupport.Timeout))
                .Throws<MqttCommunicationTimedOutException>();
        }
        finally
        {
            release.SetResult();
        }
    }

    /// <summary>Verifies that cancelled requests end when the RPC client does not react.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveExecute_DisposalDoesNotWaitForClientAsync()
    {
        var response = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var rpc = Substitute.For<IMqttRpcClient>();
        _ = rpc.ExecuteAsync(
                Arg.Any<string>(),
                Arg.Any<byte[]>(),
                Arg.Any<MqttQualityOfServiceLevel>(),
                Arg.Any<IDictionary<string, object>>(),
                Arg.Any<CancellationToken>())
            .Returns(response.Task);
        var subscription = await rpc.ObserveExecute(UnansweredMethod, Payload)
            .SubscribeAsync(static (_, _) => ValueTask.CompletedTask, CancellationToken.None)
            .AsTask()
            .WaitAsync(ServerTestSupport.Timeout);

        await subscription.DisposeAsync().AsTask().WaitAsync(ServerTestSupport.Timeout);
        response.SetException(new MqttCommunicationException("The connection was lost."));

        await Assert.That(response.Task.IsFaulted).IsTrue();
    }
}
