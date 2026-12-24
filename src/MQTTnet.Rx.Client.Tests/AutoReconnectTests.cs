// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Async;
using ClientChannel = System.Threading.Channels.Channel;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the recovery of lost connections.</summary>
public sealed class AutoReconnectTests
{
    /// <summary>The number of connections after one recovery.</summary>
    private const int RecoveredConnectCount = 2;

    /// <summary>The longest time to wait for a result.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(15);

    /// <summary>The delay between two attempts.</summary>
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);

    /// <summary>A policy that waits the same time before every attempt.</summary>
    private static readonly MqttReconnectPolicy Policy = MqttReconnectPolicy.Fixed(Delay, 0);

    /// <summary>Verifies that a refused reconnect is repeated until the broker accepts the client.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RefusedReconnectIsRepeatedAsync(bool asynchronous)
    {
        var clock = new SteppedTimeProvider();
        var answers = new Queue<MqttClientConnectResult>([new(), CreateRefusal(), new()]);
        using var client = new ScriptedMqttClient { ConnectHandler = (_, _) => Task.FromResult(answers.Dequeue()) };
        await ConnectAsync(client);
        var emitted = ClientChannel.CreateUnbounded<bool>();

        using var subscription = Monitor(Signal.Emit<IMqttClient>(client), Policy, clock, asynchronous)
            .Subscribe(value => emitted.Writer.TryWrite(value.IsConnected));
        await Assert.That(await ReadAsync(emitted)).IsTrue();
        await client.DropConnectionAsync(true);
        await AdvanceToNextAttemptAsync(clock);
        await AdvanceToNextAttemptAsync(clock);

        await Assert.That(await ReadAsync(emitted)).IsTrue();
        await Assert.That(answers).IsEmpty();
    }

    /// <summary>Verifies that a permanent refusal ends the attempts and that later failures do not restart them.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task PermanentRefusalEndsTheAttemptsAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        client.ConnectHandler = static (_, _) => Task.FromResult(CreateRefusal());
        var policy = MqttReconnectPolicy.Exponential(Delay, Delay, 0);
        var failed = ClientChannel.CreateUnbounded<Exception>();
        await using var subscription = await Signal.Emit<IMqttClient>(client).ToAsyncSource()
            .WithAutoReconnect(policy, clock)
            .SubscribeAsync(
                static (_, _) => ValueTask.CompletedTask,
                (exception, _) => failed.Writer.WriteAsync(exception, CancellationToken.None),
                static _ => ValueTask.CompletedTask,
                CancellationToken.None);

        await client.DropConnectionAsync(true);
        await AdvanceToNextAttemptAsync(clock);
        var failure = await ReadAsync(failed);
        await client.DropConnectionAsync(false);
        var timersAfterLateFailure = clock.ActiveTimerCount;
        await client.DropConnectionAsync(true);

        await Assert.That(failure).IsTypeOf<MqttClientConnectRejectedException>();
        await Assert.That(timersAfterLateFailure).IsZero();
        await Assert.That(clock.ActiveTimerCount).IsEqualTo(1);
    }

    /// <summary>Verifies that the synchronous sequence fails when the policy ends the attempts.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ExhaustedPolicyFailsTheSequenceAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        client.ConnectHandler = static (_, _) => Task.FromException<MqttClientConnectResult>(new MqttCommunicationException("offline"));
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = Signal.Emit<IMqttClient>(client)
            .WithAutoReconnect(MqttReconnectPolicy.Fixed(Delay, 1), clock)
            .Subscribe(static _ => { }, completion.SetException, completion.SetResult);

        await client.DropConnectionAsync(true);
        await AdvanceToNextAttemptAsync(clock);

        await Assert.That(async () => await completion.Task.WaitAsync(OperationTimeout)).Throws<MqttCommunicationException>();
        await Assert.That(client.GetDisconnectedHandlerCount()).IsZero();
    }

    /// <summary>Verifies that a connection lost while the observer handles the client is restored.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ConnectionLostDuringTheNotificationIsRestoredAsync(bool asynchronous)
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        var emitted = ClientChannel.CreateUnbounded<int>();

        async ValueTask HandleAsync(IMqttClient value)
        {
            if (value.IsConnected && client.ConnectCount == 1)
            {
                await client.DropConnectionAsync(true);
            }

            await emitted.Writer.WriteAsync(client.ConnectCount);
        }

        IAsyncDisposable? subscription = null;
        IDisposable? direct = null;
        if (asynchronous)
        {
            subscription = await Signal.Emit<IMqttClient>(client).ToAsyncSource()
                .WithAutoReconnect(Policy, clock)
                .SubscribeAsync((value, _) => HandleAsync(value), CancellationToken.None);
        }
        else
        {
            direct = Signal.Emit<IMqttClient>(client).WithAutoReconnect(Policy, clock).Subscribe(value => _ = HandleAsync(value).AsTask());
        }

        _ = await ReadAsync(emitted);
        await AdvanceToNextAttemptAsync(clock);

        await Assert.That(await ReadAsync(emitted)).IsEqualTo(RecoveredConnectCount);
        direct?.Dispose();
        await (subscription?.DisposeAsync() ?? ValueTask.CompletedTask);
    }

    /// <summary>Verifies that clients that drop together are all restored after their source completed.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task EveryClientOfACompletedSourceIsRestoredAsync(bool asynchronous)
    {
        var clock = new SteppedTimeProvider();
        using var first = new ScriptedMqttClient();
        using var second = new ScriptedMqttClient();
        await ConnectAsync(first);
        await ConnectAsync(second);
        var emitted = ClientChannel.CreateUnbounded<IMqttClient>();
        using var subscription = Monitor(Signal.FromEnumerable<IMqttClient>([first, second]), Policy, clock, asynchronous)
            .Subscribe(value => emitted.Writer.TryWrite(value));
        await Assert.That(await ReadAsync(emitted)).IsSameReferenceAs(first);
        await Assert.That(await ReadAsync(emitted)).IsSameReferenceAs(second);

        await first.DropConnectionAsync(true);
        await second.DropConnectionAsync(true);
        _ = await clock.NextTimerAsync(Delay, OperationTimeout);
        _ = await clock.NextTimerAsync(Delay, OperationTimeout);
        clock.Advance(Delay);
        IMqttClient[] restored = [await ReadAsync(emitted), await ReadAsync(emitted)];

        await Assert.That(restored).IsEquivalentTo(new IMqttClient[] { first, second });
    }

    /// <summary>Verifies that disposal cancels a pending attempt and detaches every handler.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task DisposalCancelsAPendingAttemptAsync(bool asynchronous)
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        var emitted = ClientChannel.CreateUnbounded<IMqttClient>();
        var subscription = Monitor(Signal.Emit<IMqttClient>(client), Policy, clock, asynchronous)
            .Subscribe(value => emitted.Writer.TryWrite(value));
        _ = await ReadAsync(emitted);
        await client.DropConnectionAsync(true);
        _ = await clock.NextTimerAsync(Delay, OperationTimeout);

        subscription.Dispose();
        await WaitUntilAsync(() => client.GetDisconnectedHandlerCount() == 0 && clock.ActiveTimerCount == 0);
        clock.Advance(Delay);

        await Assert.That(client.ConnectCount).IsEqualTo(1);
    }

    /// <summary>Verifies that disposal cancels an attempt that waits for the broker.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task DisposalCancelsAnActiveAttemptAsync()
    {
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.ConnectHandler = async (_, cancellationToken) =>
        {
            started.SetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            finally
            {
                cancelled.SetResult();
            }

            return new();
        };
        List<Exception> failures = [];
        var subscription = Signal.Emit<IMqttClient>(client).WithAutoReconnect(MqttReconnectPolicy.Fixed(TimeSpan.Zero, 0), TimeProvider.System)
            .Subscribe(static _ => { }, failures.Add, static () => { });
        await client.DropConnectionAsync(true);
        await started.Task.WaitAsync(OperationTimeout);

        subscription.Dispose();
        await cancelled.Task.WaitAsync(OperationTimeout);

        await Assert.That(failures).IsEmpty();
        await Assert.That(client.ConnectCount).IsEqualTo(RecoveredConnectCount);
    }

    /// <summary>Verifies that nothing is reported after the disposal.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task DisposedSubscriptionIgnoresNotificationsAsync()
    {
        var observer = Substitute.For<IObserver<IMqttClient>>();
        var asyncObserver = Substitute.For<IObserverAsync<IMqttClient>>();
        var subscription = new AutoReconnectSubscription(observer, Policy, TimeProvider.System);
        var asyncSubscription = new AsyncAutoReconnectSubscription(asyncObserver, Policy, TimeProvider.System, CancellationToken.None);

        subscription.Dispose();
        subscription.Dispose();
        subscription.OnError(new InvalidOperationException("late"));
        await asyncSubscription.DisposeAsync();
        await asyncSubscription.DisposeAsync();

        await Assert.That(observer.ReceivedCalls()).IsEmpty();
        await Assert.That(asyncObserver.ReceivedCalls()).IsEmpty();
    }

    /// <summary>Verifies that a client which arrives after the disposal keeps no handlers.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ClientAfterTheDisposalIsNotMonitoredAsync()
    {
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        IObserver<IMqttClient>? source = null;
        var clients = new ScriptedObservable<IMqttClient>((_, observer) =>
        {
            source = observer;
            return Substitute.For<IDisposable>();
        });
        List<IMqttClient> emitted = [];
        var subscription = clients.WithAutoReconnect(Policy, TimeProvider.System).Subscribe(emitted.Add);

        subscription.Dispose();
        source!.OnNext(client);

        await Assert.That(emitted).IsEmpty();
        await Assert.That(client.GetDisconnectedHandlerCount()).IsEqualTo(0);
    }

    /// <summary>Verifies that a replaced connection is reported once and that a late event is ignored.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ReplacedConnectionIsReportedOnceAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        var emitted = ClientChannel.CreateUnbounded<IMqttClient>();
        using var subscription = Signal.Emit<IMqttClient>(client).WithAutoReconnect(Policy, clock)
            .Subscribe(value => emitted.Writer.TryWrite(value));
        _ = await ReadAsync(emitted);

        await client.RaiseDisconnectedAsync();
        await Assert.That(clock.ActiveTimerCount).IsZero();
        await client.RaiseConnectedAsync();
        await client.RaiseDisconnectedAsync();
        await AdvanceToNextAttemptAsync(clock);
        _ = await ReadAsync(emitted);

        await Assert.That(client.ConnectCount).IsEqualTo(1);
        await Assert.That(emitted.Reader.TryRead(out _)).IsFalse();
    }

    /// <summary>Verifies that a client that lost its connection before it was monitored is restored.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ConnectionLostBeforeMonitoringIsRestoredAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        client.SetConnected(false);
        var emitted = ClientChannel.CreateUnbounded<IMqttClient>();
        using var subscription = Signal.Emit<IMqttClient>(client).WithAutoReconnect(Policy, clock)
            .Subscribe(value => emitted.Writer.TryWrite(value));

        await AdvanceToNextAttemptAsync(clock);

        await Assert.That((await ReadAsync(emitted)).IsConnected).IsTrue();
    }

    /// <summary>Verifies that an observer that throws during a recovery ends the sequence with its exception.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ObserverFailureDuringARecoveryIsReportedAsync()
    {
        var clock = new SteppedTimeProvider();
        using var client = new ScriptedMqttClient();
        await ConnectAsync(client);
        client.SetConnected(false);
        var failed = ClientChannel.CreateUnbounded<Exception>();
        using var subscription = new AutoReconnectSubscription(
            new CallbackObserver(static _ => throw new InvalidOperationException("The observer failed."), value => failed.Writer.TryWrite(value)),
            Policy,
            clock).Start(Signal.Emit<IMqttClient>(client));

        await AdvanceToNextAttemptAsync(clock);

        await Assert.That(await ReadAsync(failed)).IsTypeOf<InvalidOperationException>();
    }

    /// <summary>Verifies that the end of a source without clients is forwarded.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task EndOfASourceWithoutClientsIsForwardedAsync(bool asynchronous)
    {
        var failure = new InvalidOperationException("The source failed.");

        var completed = await Monitor(Signal.Empty<IMqttClient>(), Policy, TimeProvider.System, asynchronous).CollectAsync(OperationTimeout);

        await Assert.That(completed).IsEmpty();
        await Assert.That(async () => await Monitor(Signal.Fail<IMqttClient>(failure), Policy, TimeProvider.System, asynchronous)
            .CollectAsync(OperationTimeout)).Throws<InvalidOperationException>();
    }

    /// <summary>Verifies recovery against a broker that drops the client and refuses it for a while.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task BrokerThatRefusesForAWhileIsRecoveredAsync(bool asynchronous)
    {
        const string ClientId = "auto-reconnect";
        const int Refusals = 3;
        await using var broker = await LiveMqttBroker.StartAsync();
        using var client = new MqttClientFactory().CreateMqttClient();
        var options = new MqttClientOptionsBuilder().WithClientId(ClientId).WithTcpServer("127.0.0.1", broker.Port).Build();
        var emitted = ClientChannel.CreateUnbounded<bool>();
        var policy = MqttReconnectPolicy.Fixed(TimeSpan.FromMilliseconds(1), 0);
        using var subscription = Monitor(Signal.Emit(client).WithClientOptions(options), policy, TimeProvider.System, asynchronous)
            .Subscribe(value => emitted.Writer.TryWrite(value.IsConnected));
        await Assert.That(await ReadAsync(emitted)).IsTrue();
        var refused = 0;
        broker.Server.ValidatingConnectionAsync += args =>
        {
            refused++;
            args.ReasonCode = refused > Refusals ? MqttConnectReasonCode.Success : MqttConnectReasonCode.ServerUnavailable;
            return Task.CompletedTask;
        };

        await broker.Server.DisconnectClientAsync(ClientId, new() { ReasonCode = MqttDisconnectReasonCode.AdministrativeAction });

        await Assert.That(await ReadAsync(emitted)).IsTrue();
        await Assert.That(refused).IsEqualTo(Refusals + 1);
    }

    /// <summary>Verifies the policy overloads and their argument checks.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task PolicyOverloadsCheckTheirArgumentsAsync()
    {
        var clients = Signal.Empty<IMqttClient>();
        var asynchronous = clients.ToAsyncSource();

        await Assert.That(await clients.WithAutoReconnect(Policy).CollectAsync(OperationTimeout)).IsEmpty();
        await Assert.That(await asynchronous.WithAutoReconnect(Policy).ToObservable().CollectAsync(OperationTimeout)).IsEmpty();
        await Assert.That(await clients.WithAutoReconnect(null).CollectAsync(OperationTimeout)).IsEmpty();
        await Assert.That(await asynchronous.WithAutoReconnect(null).ToObservable().CollectAsync(OperationTimeout)).IsEmpty();
        await Assert.That(() => clients.WithAutoReconnect((MqttReconnectPolicy)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => asynchronous.WithAutoReconnect(Policy, null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Monitors clients through the synchronous or asynchronous sequence.</summary>
    /// <param name="clients">The clients.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="clock">The time source.</param>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>The monitored clients.</returns>
    private static IObservable<IMqttClient> Monitor(
        IObservable<IMqttClient> clients,
        MqttReconnectPolicy policy,
        TimeProvider clock,
        bool asynchronous) =>
        asynchronous
            ? clients.ToAsyncSource().WithAutoReconnect(policy, clock).ToObservable()
            : clients.WithAutoReconnect(policy, clock);

    /// <summary>Connects a scripted client.</summary>
    /// <param name="client">The client.</param>
    /// <returns>A task that completes when the client is connected.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<MqttClientConnectResult> ConnectAsync(ScriptedMqttClient client) =>
        client.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer("localhost").Build());

    /// <summary>Creates the answer of a broker that refuses a connection.</summary>
    /// <returns>The refusal.</returns>
    private static MqttClientConnectResult CreateRefusal() => new() { ResultCode = MqttClientConnectResultCode.NotAuthorized };

    /// <summary>Waits until the next attempt is scheduled and starts it.</summary>
    /// <param name="clock">The clock.</param>
    /// <returns>A task that completes when the attempt was started.</returns>
    private static async Task AdvanceToNextAttemptAsync(SteppedTimeProvider clock) =>
        clock.Advance(await clock.NextTimerAsync(Delay, OperationTimeout));

    /// <summary>Reads the next value of a channel.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="channel">The channel.</param>
    /// <returns>The value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<T> ReadAsync<T>(Channel<T> channel) =>
        channel.Reader.ReadAsync().AsTask().WaitAsync(OperationTimeout);

    /// <summary>Waits until a condition holds.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns>A task that completes when the condition holds.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var cancellation = new CancellationTokenSource(OperationTimeout);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1));
        while (!condition())
        {
            _ = await timer.WaitForNextTickAsync(cancellation.Token);
        }
    }

    /// <summary>Passes notifications to callbacks without handling their exceptions.</summary>
    /// <param name="onNext">Receives each client.</param>
    /// <param name="onError">Receives the failure.</param>
    private sealed class CallbackObserver(Action<IMqttClient> onNext, Action<Exception> onError) : IObserver<IMqttClient>
    {
        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnCompleted() => onError(new InvalidOperationException("The sequence must not complete."));

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnError(Exception error) => onError(error);

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnNext(IMqttClient value) => onNext(value);
    }
}
