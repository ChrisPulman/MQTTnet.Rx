// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif
#if REACTIVE_SHIM
using ClientImplementation = MQTTnet.Rx.Client.Reactive.ResilientClient.Internal.ResilientMqttClient;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using ClientImplementation = MQTTnet.Rx.Client.ResilientClient.Internal.ResilientMqttClient;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that connection failures reach the observers of a client sequence.</summary>
public sealed class ClientConnectFailureTests
{
    /// <summary>The number of observers that share one client.</summary>
    private const int SharedObserverCount = 2;

    /// <summary>The longest time to wait for a result.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(15);

    /// <summary>The connection timeout used against a broker that never answers.</summary>
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromMilliseconds(200);

    /// <summary>Verifies that an unreachable broker produces an error.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task UnreachableBrokerFailsTheSequenceAsync(bool asynchronous)
    {
        using var client = new MqttClientFactory().CreateMqttClient();
        var port = GetUnusedPort();

        await Assert.That(async () => await Connect(client, port, OperationTimeout, asynchronous).FirstAsync(OperationTimeout))
            .Throws<MqttCommunicationException>();
        await Assert.That(client.IsConnected).IsFalse();
    }

    /// <summary>Verifies that a refused CONNACK produces an error that carries the answer of the broker.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RefusedConnectionFailsTheSequenceAsync(bool asynchronous)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        broker.Server.ValidatingConnectionAsync += static args =>
        {
            args.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
            return Task.CompletedTask;
        };
        using var client = new MqttClientFactory().CreateMqttClient();

        var failure = await Assert.That(async () => await Connect(client, broker.Port, OperationTimeout, asynchronous).FirstAsync(OperationTimeout))
            .Throws<MqttClientConnectRejectedException>();

        await Assert.That(failure!.ConnectResult!.ResultCode).IsEqualTo(MqttClientConnectResultCode.BadUserNameOrPassword);
        await Assert.That(client.IsConnected).IsFalse();
    }

    /// <summary>Verifies that the configured timeout applies to a broker that accepts TCP and never answers.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SilentBrokerFailsWithinTheConfiguredTimeoutAsync(bool asynchronous)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var client = new MqttClientFactory().CreateMqttClient();

        await Assert.That(async () => await Connect(client, port, ConnectTimeout, asynchronous).FirstAsync(OperationTimeout))
            .Throws<MqttCommunicationTimedOutException>();
    }

    /// <summary>Verifies that the direct connect operations apply the configured timeout and return a refusal.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task DirectConnectAppliesTheTimeoutAndReturnsTheRefusalAsync()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var silent = CreateOptions(((IPEndPoint)listener.LocalEndpoint).Port, ConnectTimeout);
        using var client = new MqttClientFactory().CreateMqttClient();
        using var refused = new ScriptedMqttClient { ConnectHandler = static (_, _) => Task.FromResult(CreateRefusal()) };

        await Assert.That(async () => await client.Connect(silent).FirstAsync(OperationTimeout))
            .Throws<MqttCommunicationTimedOutException>();
        var result = await refused.ObserveConnect(silent).ToObservable().FirstAsync(OperationTimeout);

        await Assert.That(result.ResultCode).IsEqualTo(MqttClientConnectResultCode.NotAuthorized);
    }

    /// <summary>Verifies that every reconnect operation reports a refusal as a failure.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ReconnectOperationsReportARefusalAsync()
    {
        using var client = new ScriptedMqttClient { ConnectHandler = static (_, _) => Task.FromResult(CreateRefusal()) };
        IMqttClient direct = client;
        var clients = Signal.Emit(direct);

        await Assert.That(async () => await direct.Reconnect().FirstAsync(OperationTimeout)).Throws<InvalidOperationException>();
        _ = await direct.Connect(CreateOptions(1, OperationTimeout)).FirstAsync(OperationTimeout);

        await Assert.That(async () => await direct.Reconnect().FirstAsync(OperationTimeout)).Throws<MqttClientConnectRejectedException>();
        await Assert.That(async () => await direct.ObserveReconnect().ToObservable().FirstAsync(OperationTimeout))
            .Throws<MqttClientConnectRejectedException>();
        await Assert.That(async () => await clients.Reconnect().FirstAsync(OperationTimeout))
            .Throws<MqttClientConnectRejectedException>();
        await Assert.That(async () => await clients.ToAsyncSource().Reconnect().ToObservable().FirstAsync(OperationTimeout))
            .Throws<MqttClientConnectRejectedException>();
    }

    /// <summary>Verifies that cancellation by the caller is not reported as a timeout.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task CallerCancellationIsNotATimeoutAsync()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        Task<MqttClientConnectResult> WaitForCancellationAsync(MqttClientOptions _, CancellationToken token)
        {
            entered.SetResult();
            return new TaskCompletionSource<MqttClientConnectResult>(TaskCreationOptions.RunContinuationsAsynchronously).Task.WaitAsync(token);
        }

        var client = new ScriptedMqttClient { ConnectHandler = WaitForCancellationAsync };
        var connecting = MqttClientConnector.EnsureConnectedAsync(client, CreateOptions(1, OperationTimeout), cancellation.Token);
        await entered.Task.WaitAsync(OperationTimeout);
        await cancellation.CancelAsync();

        await Assert.That(async () => await connecting.WaitAsync(OperationTimeout)).Throws<OperationCanceledException>();
        client.Dispose();
    }

    /// <summary>Verifies that observers of one client share a connection attempt.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ObserversOfOneClientShareAConnectionAttemptAsync()
    {
        var answer = new TaskCompletionSource<MqttClientConnectResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var client = new ScriptedMqttClient { ConnectHandler = (_, _) => answer.Task };
        var clients = Signal.Emit<IMqttClient>(client).WithClientOptions(CreateOptions(1, OperationTimeout));

        var first = clients.FirstAsync(OperationTimeout);
        var second = clients.FirstAsync(OperationTimeout);
        answer.SetResult(new());
        var connected = await Task.WhenAll(first, second);

        await Assert.That(connected).Count().IsEqualTo(SharedObserverCount);
        await Assert.That(client.ConnectCount).IsEqualTo(1);
    }

    /// <summary>Verifies that a waiting observer makes its own attempt when the shared one fails.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task WaitingObserverConnectsAfterAnotherAttemptFailedAsync()
    {
        var answer = new TaskCompletionSource<MqttClientConnectResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var answers = new Queue<Task<MqttClientConnectResult>>([answer.Task, Task.FromResult(new MqttClientConnectResult())]);
        using var client = new ScriptedMqttClient { ConnectHandler = (_, _) => answers.Dequeue() };
        var clients = Signal.Emit<IMqttClient>(client).ToAsyncSource().WithClientOptions(CreateOptions(1, OperationTimeout)).ToObservable();

        var first = clients.FirstAsync(OperationTimeout);
        var second = clients.FirstAsync(OperationTimeout);
        answer.SetException(new MqttCommunicationException("The network is down."));

        await Assert.That(async () => await first).Throws<MqttCommunicationException>();
        await Assert.That(await second).IsSameReferenceAs(client);
        await Assert.That(client.ConnectCount).IsEqualTo(SharedObserverCount);
    }

    /// <summary>Verifies that connected clients are emitted without an attempt and completion is forwarded.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ConnectedClientsAreEmittedAndCompletionIsForwardedAsync()
    {
        using var client = new ScriptedMqttClient();
        client.SetConnected(true);
        var clients = Signal.Emit<IMqttClient>(client);

        var direct = await TestClientCreate.WithClientOptions(clients, CreateOptions(1, OperationTimeout)).CollectAsync(OperationTimeout);
        var asynchronous = await TestClientCreate
            .WithClientOptions(clients.ToAsyncSource(), CreateOptions(1, OperationTimeout)).ToObservable().CollectAsync(OperationTimeout);
        await MqttClientConnector.EnsureConnectedAsync(client, CreateOptions(1, OperationTimeout), CancellationToken.None);

        await Assert.That(direct).Count().IsEqualTo(1);
        await Assert.That(asynchronous).Count().IsEqualTo(1);
        await Assert.That(client.ConnectCount).IsZero();
    }

    /// <summary>Verifies that a client without a connect result counts as connected.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ClientWithoutAConnectResultIsEmittedAsync()
    {
        using var client = Substitute.For<IMqttClient>();
        _ = client.ConnectAsync(Arg.Any<MqttClientOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<MqttClientConnectResult>(null!));

        var connected = await Signal.Emit(client).WithClientOptions(CreateOptions(1, OperationTimeout)).FirstAsync(OperationTimeout);

        await Assert.That(connected).IsSameReferenceAs(client);
    }

    /// <summary>Verifies that errors and completion of the client sources are forwarded.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SourceTerminationIsForwardedAsync()
    {
        var failure = new InvalidOperationException("The source failed.");
        using var resilient = new MockResilientMqttClient();
        using var broken = Substitute.For<IResilientMqttClient>();
        _ = broken.StartAsync(Arg.Any<ResilientMqttClientOptions>()).Returns(Task.FromException(failure));

        await Assert.That(async () => await Signal.Fail<IMqttClient>(failure)
            .WithClientOptions(static _ => { }).CollectAsync(OperationTimeout)).Throws<InvalidOperationException>();
        await Assert.That(async () => await Signal.Fail<IResilientMqttClient>(failure)
            .WithResilientClientOptions(ConfigureResilient).CollectAsync(OperationTimeout)).Throws<InvalidOperationException>();
        await Assert.That(async () => await Signal.Emit(broken)
            .WithResilientClientOptions(ConfigureResilient).CollectAsync(OperationTimeout)).Throws<InvalidOperationException>();
        var started = await Signal.Emit<IResilientMqttClient>(resilient)
            .WithResilientClientOptions(ConfigureResilient).CollectAsync(OperationTimeout);

        await Assert.That(started).Count().IsEqualTo(1);
    }

    /// <summary>Verifies that sequences which share a resilient client wait for its start instead of failing.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SharedResilientClientIsStartedOnceAsync(bool asynchronous)
    {
        using IResilientMqttClient client = new ClientImplementation(new ScriptedMqttClient(), new MqttNetEventLogger());
        var stored = new TaskCompletionSource<IList<ResilientMqttApplicationMessage>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var storage = Substitute.For<IResilientMqttClientStorage>();
        _ = storage.LoadQueuedMessagesAsync().Returns(stored.Task);
        var clients = Signal.Emit(client);
        var started = asynchronous
            ? clients.ToAsyncSource().WithResilientClientOptions(Configure).ToObservable()
            : clients.WithResilientClientOptions(Configure);

        var first = started.FirstAsync(OperationTimeout);
        var second = started.FirstAsync(OperationTimeout);
        stored.SetResult([]);

        await Assert.That(await first).IsSameReferenceAs(client);
        await Assert.That(await second).IsSameReferenceAs(client);
        _ = await storage.Received(1).LoadQueuedMessagesAsync();

        void Configure(ResilientMqttClientOptionsBuilder options)
        {
            ConfigureResilient(options);
            _ = options.WithStorage(storage);
        }
    }

    /// <summary>Verifies that a client which starts can be used again by a callback of its start.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task StartCallbackCanUseTheClientAgainAsync()
    {
        using var client = Substitute.For<IResilientMqttClient>();
        IResilientMqttClient? nested = null;
        _ = client.StartAsync(Arg.Any<ResilientMqttClientOptions>(), Arg.Any<CancellationToken>()).Returns(_ => StartAsync());

        var started = await Start().FirstAsync(OperationTimeout);

        await Assert.That(started).IsSameReferenceAs(client);
        await Assert.That(nested).IsSameReferenceAs(client);

        IObservable<IResilientMqttClient> Start() =>
            Signal.Emit(client).ToAsyncSource().WithResilientClientOptions(ConfigureResilient).ToObservable();

        async Task StartAsync()
        {
            _ = client.IsStarted.Returns(true);
            nested = await Start().FirstAsync(OperationTimeout);
        }
    }

    /// <summary>Connects a client through the synchronous or asynchronous sequence.</summary>
    /// <param name="client">The client.</param>
    /// <param name="port">The broker port.</param>
    /// <param name="timeout">The time in which the broker must answer.</param>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>The connected clients.</returns>
    private static IObservable<IMqttClient> Connect(IMqttClient client, int port, TimeSpan timeout, bool asynchronous)
    {
        var clients = Signal.Emit(client);
        return asynchronous
            ? clients.ToAsyncSource().WithClientOptions(options => Configure(options, port, timeout)).ToObservable()
            : clients.WithClientOptions(options => Configure(options, port, timeout));
    }

    /// <summary>Creates connection options for a loopback port.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="timeout">The time in which the broker must answer.</param>
    /// <returns>The options.</returns>
    private static MqttClientOptions CreateOptions(int port, TimeSpan timeout)
    {
        var builder = new MqttClientOptionsBuilder();
        Configure(builder, port, timeout);
        return builder.Build();
    }

    /// <summary>Configures a connection to a loopback port.</summary>
    /// <param name="options">The options to configure.</param>
    /// <param name="port">The broker port.</param>
    /// <param name="timeout">The time in which the broker must answer.</param>
    private static void Configure(MqttClientOptionsBuilder options, int port, TimeSpan timeout) =>
        _ = options.WithTcpServer(IPAddress.Loopback.ToString(), port).WithTimeout(timeout);

    /// <summary>Configures a resilient client that is never connected.</summary>
    /// <param name="options">The options to configure.</param>
    private static void ConfigureResilient(ResilientMqttClientOptionsBuilder options) =>
        _ = options.WithClientOptions(static client => Configure(client, 1, OperationTimeout));

    /// <summary>Creates the answer of a broker that refuses a connection.</summary>
    /// <returns>The refusal.</returns>
    private static MqttClientConnectResult CreateRefusal() => new() { ResultCode = MqttClientConnectResultCode.NotAuthorized };

    /// <summary>Finds a loopback port that nothing listens on.</summary>
    /// <returns>The port.</returns>
    private static int GetUnusedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
