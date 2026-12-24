// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
using MQTTnet.Rx.Extensions.Rpc;
#endif
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the RPC responder against the RPC client.</summary>
public sealed class RpcResponderTests
{
    /// <summary>The served method.</summary>
    private const string Method = "echo";

    /// <summary>The request filter of the served method.</summary>
    private const string RequestFilter = "MQTTnet.RPC/+/echo";

    /// <summary>The method that the outer method calls.</summary>
    private const string InnerMethod = "inner";

    /// <summary>The method that calls the inner method.</summary>
    private const string OuterMethod = "outer";

    /// <summary>The response to the request text.</summary>
    private const string ResponseText = "echo:request";

    /// <summary>The request text.</summary>
    private const string RequestText = "request";

    /// <summary>The time after which an unanswered request ends.</summary>
    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(200);

    /// <summary>Verifies that a responder answers MQTT 3.1.1 and MQTT 5 requests.</summary>
    /// <param name="version">The protocol of the requester.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(MqttProtocolVersion.V311)]
    [Arguments(MqttProtocolVersion.V500)]
    public async Task HandleRpc_AnswersRequestAsync(MqttProtocolVersion version)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        using var requester = await ServerTestSupport.ConnectAsync(
            broker.Port,
            $"requester-{version}",
            builder => builder.WithProtocolVersion(version));
        using var rpc = requester.CreateRpcClient();
        var handled = new SignalRecorder<MqttRpcHandledRequest>();
        using var responder = await broker.SubscribeWhenReadyAsync(
            RequestFilter,
            () => broker.BridgeClient.HandleRpc(Method, EchoAsync).Subscribe(handled));

        var response = await rpc.ExecuteString(ServerTestSupport.Timeout, Method, RequestText)
            .FirstAsync(ServerTestSupport.Timeout);
        var outcome = await handled.NextAsync();

        await Assert.That(response).IsEqualTo(ResponseText);
        await Assert.That(outcome.Failure).IsNull();
        await Assert.That(outcome.Request.MethodName).IsEqualTo(Method);
        await Assert.That(outcome.Request.ResponseTopic).EndsWith("/echo/response");
    }

    /// <summary>Verifies that a subscribed asynchronous responder is ready and survives a failing handler.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveHandleRpc_ReportsFailureAndContinuesAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        using var rpc = broker.ProbeClient.CreateRpcClient();
        var handled = new SignalRecorder<MqttRpcHandledRequest>();
        await using var responder = await broker.BridgeClient
            .ObserveHandleRpc(
                Method,
                static (request, cancellationToken) => request.Payload.Length == 0
                    ? throw new InvalidOperationException("The request is empty.")
                    : EchoAsync(request, cancellationToken),
                MqttQualityOfServiceLevel.AtLeastOnce)
            .SubscribeAsync(handled, CancellationToken.None);

        await Assert.That(async () => await rpc.ObserveExecuteString(ShortTimeout, Method, string.Empty)
                .FirstAsync(ServerTestSupport.Timeout))
            .Throws<Exception>();
        var response = await rpc.ObserveExecuteString(ServerTestSupport.Timeout, Method, RequestText)
            .FirstAsync(ServerTestSupport.Timeout);
        var failed = await handled.NextAsync();
        var succeeded = await handled.NextAsync();

        await Assert.That(response).IsEqualTo(ResponseText);
        await Assert.That(failed.Failure).IsTypeOf<InvalidOperationException>();
        await Assert.That(succeeded.Failure).IsNull();
    }

    /// <summary>Verifies that a handler can send its own request with the client of the responder.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveHandleRpc_HandlerCanRequestWithSameClientAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        using var probe = broker.ProbeClient.CreateRpcClient();
        using var bridge = broker.BridgeClient.CreateRpcClient();
        await using var inner = await broker.ProbeClient.ObserveHandleRpc(InnerMethod, EchoAsync)
            .SubscribeAsync(new SignalRecorder<MqttRpcHandledRequest>(), CancellationToken.None);
        await using var outer = await broker.BridgeClient
            .ObserveHandleRpc(
                OuterMethod,
                async (request, cancellationToken) =>
                    await bridge.ObserveExecute(ServerTestSupport.Timeout, InnerMethod, request.Payload)
                        .FirstAsync(ServerTestSupport.Timeout))
            .SubscribeAsync(new SignalRecorder<MqttRpcHandledRequest>(), CancellationToken.None);

        var response = await probe.ExecuteString(ServerTestSupport.Timeout, OuterMethod, RequestText)
            .FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(response).IsEqualTo(ResponseText);
    }

    /// <summary>Verifies that disposing a responder cancels its handler and removes the broker subscription.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveHandleRpc_DisposeCancelsHandlerAndUnsubscribesAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        using var rpc = broker.ProbeClient.CreateRpcClient();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var unsubscribed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        broker.Server.ClientUnsubscribedTopicAsync += eventArgs =>
        {
            _ = unsubscribed.TrySetResult(eventArgs.TopicFilter);
            return Task.CompletedTask;
        };
        var responder = await broker.BridgeClient
            .ObserveHandleRpc(
                Method,
                async (_, cancellationToken) =>
                {
                    entered.SetResult();
                    try
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }
                    finally
                    {
                        cancelled.SetResult();
                    }

                    return [];
                })
            .SubscribeAsync(new SignalRecorder<MqttRpcHandledRequest>(), CancellationToken.None);
        using var request = rpc.Execute(ServerTestSupport.Timeout, Method, RequestText)
            .Subscribe(static _ => { }, static _ => { });
        await entered.Task.WaitAsync(ServerTestSupport.Timeout);

        await responder.DisposeAsync();
        await responder.DisposeAsync();

        await cancelled.Task.WaitAsync(ServerTestSupport.Timeout);
        await Assert.That(await unsubscribed.Task.WaitAsync(ServerTestSupport.Timeout)).IsEqualTo(RequestFilter);
    }

    /// <summary>Verifies that a refused subscription ends the responder with a failure.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task HandleRpc_FailsWhenBrokerRefusesSubscriptionAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        broker.Server.InterceptingSubscriptionAsync += static eventArgs =>
        {
            eventArgs.Response.ReasonCode = MqttSubscribeReasonCode.NotAuthorized;
            eventArgs.ProcessSubscription = false;
            return Task.CompletedTask;
        };
        var synchronous = new SignalRecorder<MqttRpcHandledRequest>();

        using var responder = broker.BridgeClient.HandleRpc(Method, EchoAsync).Subscribe(synchronous);
        var failure = await synchronous.EndAsync();

        await Assert.That(failure).IsTypeOf<MqttCommunicationException>();
        await Assert.That(failure!.Message).Contains("NotAuthorized");
        await Assert.That(async () => await broker.BridgeClient.ObserveHandleRpc(Method, EchoAsync)
                .SubscribeAsync(new SignalRecorder<MqttRpcHandledRequest>(), CancellationToken.None))
            .Throws<MqttCommunicationException>();
    }

    /// <summary>Verifies that a response that the broker refuses is reported as a failure.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveHandleRpc_ReportsRefusedResponseAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        broker.Server.InterceptingPublishAsync += static eventArgs =>
        {
            if (eventArgs.ApplicationMessage.Topic.EndsWith("/response", StringComparison.Ordinal))
            {
                eventArgs.ProcessPublish = false;
                eventArgs.Response.ReasonCode = MqttPubAckReasonCode.NotAuthorized;
            }

            return Task.CompletedTask;
        };
        using var rpc = broker.ProbeClient.CreateRpcClient();
        var handled = new SignalRecorder<MqttRpcHandledRequest>();
        await using var responder = await broker.BridgeClient
            .ObserveHandleRpc(Method, EchoAsync, MqttQualityOfServiceLevel.AtLeastOnce)
            .SubscribeAsync(handled, CancellationToken.None);

        await Assert.That(async () => await rpc.ExecuteString(ShortTimeout, Method, RequestText).FirstAsync(ServerTestSupport.Timeout))
            .Throws<MqttCommunicationTimedOutException>();
        var outcome = await handled.NextAsync();

        await Assert.That(outcome.Failure).IsTypeOf<MqttCommunicationException>();
        await Assert.That(outcome.Failure!.Message).Contains("NotAuthorized");
    }

    /// <summary>Verifies that a responder of a closed connection can be disposed.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ObserveHandleRpc_DisposesAfterConnectionEndedAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        var responder = await broker.BridgeClient.ObserveHandleRpc(Method, EchoAsync)
            .SubscribeAsync(new SignalRecorder<MqttRpcHandledRequest>(), CancellationToken.None);
        await broker.BridgeClient.DisconnectAsync(new(), CancellationToken.None);

        await responder.DisposeAsync().AsTask().WaitAsync(ServerTestSupport.Timeout);

        await Assert.That(broker.BridgeClient.IsConnected).IsFalse();
    }

    /// <summary>Verifies that client sequences can execute a request.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ExecuteRpc_UsesEveryClientOfSequenceAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        _ = await broker.ConnectClientsAsync();
        await using var responder = await broker.BridgeClient.ObserveHandleRpc(Method, EchoAsync)
            .SubscribeAsync(new SignalRecorder<MqttRpcHandledRequest>(), CancellationToken.None);
        var payload = "request"u8.ToArray();

        var synchronous = await broker.Probe.ExecuteRpc(ServerTestSupport.Timeout, Method, payload)
            .FirstAsync(ServerTestSupport.Timeout);
        var asynchronous = await SignalAsync.Return(broker.ProbeClient)
            .ExecuteRpc(ServerTestSupport.Timeout, Method, payload)
            .FirstAsync(ServerTestSupport.Timeout);

        await Assert.That(Encoding.UTF8.GetString(synchronous)).IsEqualTo(ResponseText);
        await Assert.That(asynchronous).IsEquivalentTo(synchronous);
    }

    /// <summary>Verifies that a method name must be one topic level.</summary>
    /// <param name="methodName">The invalid name.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments("")]
    [Arguments("a/b")]
    [Arguments("+")]
    [Arguments("#")]
    public async Task HandleRpc_RejectsInvalidMethodNameAsync(string methodName)
    {
        using var client = new MqttClientFactory().CreateMqttClient();

        await Assert.That(() => client.HandleRpc(methodName, EchoAsync)).Throws<ArgumentException>();
        await Assert.That(() => client.ObserveHandleRpc(methodName, EchoAsync)).Throws<ArgumentException>();
    }

    /// <summary>Answers with the request text behind a prefix.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the handler.</param>
    /// <returns>The response payload.</returns>
    private static ValueTask<byte[]> EchoAsync(MqttRpcRequest request, CancellationToken cancellationToken) =>
        new([.. "echo:"u8, .. request.Payload]);
}
