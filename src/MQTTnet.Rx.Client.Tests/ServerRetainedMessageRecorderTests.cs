// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
using ServerCreate = MQTTnet.Rx.Server.Reactive.Create;
#else
using MQTTnet.Rx.Server;
using ServerCreate = MQTTnet.Rx.Server.Create;
#endif
using MQTTnet.Server;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies how a running broker uses a retained-message store.</summary>
public sealed class ServerRetainedMessageRecorderTests
{
    /// <summary>The number of attempts a factory makes to start a broker.</summary>
    private const int StartAttempts = 3;

    /// <summary>The number of messages in the final state.</summary>
    private const int FinalCount = 3;

    /// <summary>The number of messages after two changes.</summary>
    private const int ChangedCount = 2;

    /// <summary>The payload of the retained messages.</summary>
    private static readonly byte[] Payload = [1];

    /// <summary>Verifies that states replaced during a slow save are skipped and that the final state is saved.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task SlowStore_SkipsReplacedStatesAsync()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new ScriptedStore(async attempt =>
        {
            _ = entered.TrySetResult();
            await release.Task;
        });
        var (server, subscription) = await ServerTestSupport.StartAsync(CreateServers(store, new MqttNetNullLogger()));

        await server.UpdateRetainedMessageAsync(CreateMessage("one"));
        await entered.Task.WaitAsync(ServerTestSupport.Timeout);
        await server.UpdateRetainedMessageAsync(CreateMessage("two"));
        await server.UpdateRetainedMessageAsync(CreateMessage("three"));
        release.SetResult();
        await subscription.DisposeAsync();

        await Assert.That(store.SavedCounts).IsEquivalentTo([1, FinalCount]);
    }

    /// <summary>Verifies that a failed save is logged and repeated when the broker stops.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FailedSave_IsLoggedAndRepeatedAsync()
    {
        var logged = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var logger = new MqttNetEventLogger();
        logger.LogMessagePublished += (_, eventArgs) =>
        {
            if (eventArgs.LogMessage is { Level: MqttNetLogLevel.Error, Exception: { } exception })
            {
                _ = logged.TrySetResult(exception);
            }
        };
        var store = new ScriptedStore(static attempt =>
            attempt == 1 ? Task.FromException(new IOException("The disk is full.")) : Task.CompletedTask);
        var (server, subscription) = await ServerTestSupport.StartAsync(CreateServers(store, logger));

        await server.UpdateRetainedMessageAsync(CreateMessage("one"));
        var failure = await logged.Task.WaitAsync(ServerTestSupport.Timeout);
        await subscription.DisposeAsync();

        await Assert.That(failure).IsTypeOf<IOException>();
        await Assert.That(store.SavedCounts).IsEquivalentTo([1]);
    }

    /// <summary>Verifies that the session reports a final state that cannot be saved and still stops the broker.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FailedFinalSave_IsReportedBySessionAsync()
    {
        var store = new ScriptedStore(static _ => Task.FromException(new IOException("The disk is full.")));
        var preparation = new CountingDisposable();
        var options = new MqttServerLifetimeOptions { RetainedMessageStore = store, ConfigureBeforeStart = _ => preparation };
        var received = new TaskCompletionSource<MqttServerSession>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var subscription = await ServerCreate.MqttServerSignal(BuildWithoutEndpoint, options).SubscribeAsync(
            (value, cancellationToken) =>
            {
                _ = received.TrySetResult(value.Disposable);
                return ValueTask.CompletedTask;
            },
            CancellationToken.None);
        var session = await received.Task.WaitAsync(ServerTestSupport.Timeout);
        await session.Server.UpdateRetainedMessageAsync(CreateMessage("one"));

        await Assert.That(async () => await session.DisposeAsync()).Throws<IOException>();

        await Assert.That(session.Server.IsStarted).IsFalse();
        await Assert.That(preparation.Count).IsEqualTo(1);
    }

    /// <summary>Verifies that an event that arrives late saves the newest state instead of its own older copy.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task DelayedEvent_SavesNewestStateAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.RetainedMessageChangedAsync += _ => entered.TrySetResult() ? release.Task : Task.FromException(new IOException("The handler failed."));
        var store = new ScriptedStore(static _ => Task.CompletedTask);
        await using (await RetainedMessageRecorder.AttachAsync(server, store, new MqttNetNullLogger(), CancellationToken.None))
        {
            await server.StartAsync();
            var first = server.UpdateRetainedMessageAsync(CreateMessage("one"));
            await entered.Task.WaitAsync(ServerTestSupport.Timeout);
            var second = server.UpdateRetainedMessageAsync(CreateMessage("two"));
            release.SetResult();
            await Task.WhenAll(first, second);
        }

        await Assert.That(store.SavedCounts).IsEquivalentTo([ChangedCount]);
    }

    /// <summary>Verifies that a change is saved when the broker stops before the recorder receives the event.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task EventAfterStop_SavesStateOfEventAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        server.RetainedMessageChangedAsync += _ => server.StopAsync(new());
        var store = new ScriptedStore(static _ => Task.CompletedTask);
        await using (await RetainedMessageRecorder.AttachAsync(server, store, new MqttNetNullLogger(), CancellationToken.None))
        {
            await server.StartAsync();
            await server.UpdateRetainedMessageAsync(CreateMessage("one"));
        }

        await Assert.That(store.SavedCounts).IsEquivalentTo([1]);
    }

    /// <summary>Verifies that a store that cannot load its messages keeps the broker from starting empty.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FailedLoad_IsReportedByFactoryAsync()
    {
        var store = new ScriptedStore(static _ => Task.CompletedTask) { LoadFailure = new IOException("The share is offline.") };

        await Assert.That(async () => await ServerTestSupport.StartAsync(CreateServers(store, new MqttNetNullLogger())))
            .Throws<IOException>();

        await Assert.That(store.LoadCount).IsEqualTo(StartAttempts);
    }

    /// <summary>Creates a broker factory with a store and a logger.</summary>
    /// <param name="store">The retained-message store.</param>
    /// <param name="logger">The broker logger.</param>
    /// <returns>The server factory sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> CreateServers(
        IMqttRetainedMessageStore store,
        IMqttNetLogger logger) =>
        ServerCreate.MqttServerSignal(
            BuildWithoutEndpoint,
            new MqttServerLifetimeOptions { RetainedMessageStore = store, Logger = logger });

    /// <summary>Builds options without a network endpoint.</summary>
    /// <param name="builder">The options builder.</param>
    /// <returns>The server options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttServerOptions BuildWithoutEndpoint(MqttServerOptionsBuilder builder) =>
        builder.WithoutDefaultEndpoint().Build();

    /// <summary>Creates a retained message.</summary>
    /// <param name="topic">The message topic.</param>
    /// <returns>The retained message.</returns>
    private static MqttApplicationMessage CreateMessage(string topic) =>
        new() { Topic = topic, PayloadSegment = new(Payload), Retain = true };

    /// <summary>Counts how often it is disposed.</summary>
    private sealed class CountingDisposable : IDisposable
    {
        /// <summary>Gets how often the instance was disposed.</summary>
        internal int Count { get; private set; }

        /// <inheritdoc/>
        public void Dispose() => Count++;
    }

    /// <summary>Records the saved states and controls when a save ends.</summary>
    /// <param name="save">Runs a save attempt that is identified by its one-based number.</param>
    private sealed class ScriptedStore(Func<int, Task> save) : IMqttRetainedMessageStore
    {
        /// <summary>The number of save attempts.</summary>
        private int _saveCount;

        /// <summary>Gets the failure of every load, if any.</summary>
        internal Exception? LoadFailure { get; init; }

        /// <summary>Gets the number of load attempts.</summary>
        internal int LoadCount { get; private set; }

        /// <summary>Gets the message counts of the completed saves.</summary>
        internal List<int> SavedCounts { get; } = [];

        /// <inheritdoc/>
        public ValueTask<IReadOnlyList<MqttApplicationMessage>> LoadAsync(CancellationToken cancellationToken)
        {
            LoadCount++;
            return LoadFailure is null ? new([]) : ValueTask.FromException<IReadOnlyList<MqttApplicationMessage>>(LoadFailure);
        }

        /// <inheritdoc/>
        public async ValueTask SaveAsync(
            IReadOnlyList<MqttApplicationMessage> messages,
            CancellationToken cancellationToken)
        {
            _saveCount++;
            await save(_saveCount);
            SavedCounts.Add(messages.Count);
        }
    }
}
