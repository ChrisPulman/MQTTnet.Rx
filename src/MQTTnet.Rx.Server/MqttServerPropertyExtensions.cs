// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Provides cold reactive projections for every public MQTT server property.</summary>
public static class MqttServerPropertyExtensions
{
    /// <summary>Provides property projections for an MQTT server.</summary>
    /// <param name="server">The MQTT server.</param>
    extension(MqttServer server)
    {
        /// <summary>Captures all public server properties immediately.</summary>
        /// <returns>The current server-property snapshot.</returns>
        public MqttServerProperties Properties() => new(
            server.AcceptNewConnections,
            server.IsStarted,
            MqttPropertySnapshot.Copy(server.ServerSessionItems));

        /// <summary>Reads an arbitrary server property once per subscription.</summary>
        /// <typeparam name="T">The property value type.</typeparam>
        /// <param name="selector">Selects the property value.</param>
        /// <returns>A cold property projection.</returns>
        public IObservable<T> Property<T>(Func<MqttServer, T> selector)
        {
            ArgumentNullException.ThrowIfNull(selector);
            return CreateObservable.FromTask(_ => Task.FromResult(selector(server)));
        }

        /// <summary>Reads an arbitrary server property once per asynchronous subscription.</summary>
        /// <typeparam name="T">The property value type.</typeparam>
        /// <param name="selector">Selects the property value.</param>
        /// <returns>A cold asynchronous property projection.</returns>
        public IObservableAsync<T> ObserveProperty<T>(Func<MqttServer, T> selector)
        {
            ArgumentNullException.ThrowIfNull(selector);
            return CreateObservable.FromTaskSignal(_ => Task.FromResult(selector(server)));
        }

        /// <summary>Captures all public server properties once per subscription.</summary>
        /// <returns>A cold server-property snapshot.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerProperties> PropertySnapshots() =>
            server.Property(static value => value.Properties());

        /// <summary>Captures all public server properties once per asynchronous subscription.</summary>
        /// <returns>A cold asynchronous server-property snapshot.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerProperties> ObservePropertySnapshots() =>
            server.ObserveProperty(static value => value.Properties());

        /// <summary>Reads whether new connections are accepted once per subscription.</summary>
        /// <returns>A cold property projection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<bool> AcceptNewConnectionsValue() =>
            server.Property(static value => value.AcceptNewConnections);

        /// <summary>Reads whether new connections are accepted once per asynchronous subscription.</summary>
        /// <returns>A cold asynchronous property projection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<bool> ObserveAcceptNewConnections() =>
            server.ObserveProperty(static value => value.AcceptNewConnections);

        /// <summary>Copies server session items once per subscription.</summary>
        /// <returns>A cold session-item snapshot.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IReadOnlyDictionary<object, object?>> ServerSessionItemsSnapshot() =>
            server.Property(static value => MqttPropertySnapshot.Copy(value.ServerSessionItems));

        /// <summary>Copies server session items once per asynchronous subscription.</summary>
        /// <returns>A cold asynchronous session-item snapshot.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IReadOnlyDictionary<object, object?>> ObserveServerSessionItemsSnapshot() =>
            server.ObserveProperty(static value => MqttPropertySnapshot.Copy(value.ServerSessionItems));

        /// <summary>Emits the current started state and every subsequent lifecycle transition.</summary>
        /// <returns>A lifecycle-state sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<bool> IsStartedChanges() =>
            SignalFactory.Create<bool>(observer => new ServerStateSubscription(server, observer));

        /// <summary>Emits the current started state and every subsequent lifecycle transition asynchronously.</summary>
        /// <returns>An asynchronous lifecycle-state sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<bool> ObserveIsStartedChanges() =>
            SignalAsync.Create<bool>(async (observer, cancellationToken) =>
            {
                var subscription = new ServerStateAsyncSubscription(server, observer, cancellationToken);
                await subscription.InitializeAsync().ConfigureAwait(false);
                return subscription;
            });
    }

    /// <summary>Serializes and owns a synchronous lifecycle-state subscription.</summary>
    internal sealed class ServerStateSubscription : IDisposable
    {
        /// <summary>Serializes notifications and state changes.</summary>
#if NET9_0_OR_GREATER
        private readonly Lock _gate = new();
#else
        private readonly object _gate = new();
#endif

        /// <summary>Receives lifecycle state.</summary>
        private readonly IObserver<bool> _observer;

        /// <summary>The observed server.</summary>
        private readonly MqttServer _server;

        /// <summary>Tracks disposal.</summary>
        private bool _disposed;

        /// <summary>Tracks whether a state has been emitted.</summary>
        private bool _hasValue;

        /// <summary>Stores the last emitted state.</summary>
        private bool _value;

        /// <summary>Initializes a new instance of the <see cref="ServerStateSubscription"/> class.</summary>
        /// <param name="server">The observed server.</param>
        /// <param name="observer">The lifecycle observer.</param>
        internal ServerStateSubscription(MqttServer server, IObserver<bool> observer)
        {
            _server = server;
            _observer = observer;
            lock (_gate)
            {
                server.StartedAsync += OnStartedAsync;
                server.StoppedAsync += OnStoppedAsync;
                try
                {
                    Publish(server.IsStarted);
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            _server.StartedAsync -= OnStartedAsync;
            _server.StoppedAsync -= OnStoppedAsync;
        }

        /// <summary>Publishes one distinct serialized state.</summary>
        /// <param name="value">The lifecycle state.</param>
        internal void Publish(bool value)
        {
            lock (_gate)
            {
                if (_disposed || (_hasValue && _value == value))
                {
                    return;
                }

                _hasValue = true;
                _value = value;
                _observer.OnNext(value);
            }
        }

        /// <summary>Handles a server started event.</summary>
        /// <param name="_">The unused event arguments.</param>
        /// <returns>A completed task.</returns>
        private Task OnStartedAsync(EventArgs _)
        {
            Publish(true);
            return Task.CompletedTask;
        }

        /// <summary>Handles a server stopped event.</summary>
        /// <param name="_">The unused event arguments.</param>
        /// <returns>A completed task.</returns>
        private Task OnStoppedAsync(EventArgs _)
        {
            Publish(false);
            return Task.CompletedTask;
        }
    }

    /// <summary>Owns an asynchronous lifecycle-state subscription.</summary>
    /// <param name="server">The observed server.</param>
    /// <param name="observer">The lifecycle observer.</param>
    /// <param name="cancellationToken">Cancels notifications.</param>
    /// <remarks>
    /// An idle observer is called before the server operation completes. The event handlers queue the state and do not
    /// wait for the observer, because the server waits for its event handlers. The observer can therefore start
    /// and stop the server while it handles a state.
    /// </remarks>
    internal sealed class ServerStateAsyncSubscription(
        MqttServer server,
        IObserverAsync<bool> observer,
        CancellationToken cancellationToken) : IAsyncDisposable
    {
        /// <summary>Queues the states that the observer has not received yet.</summary>
        private readonly Channel<bool> _states = System.Threading.Channels.Channel.CreateUnbounded<bool>(
            new UnboundedChannelOptions { AllowSynchronousContinuations = true });

        /// <summary>Tracks disposal.</summary>
        private int _disposed;

        /// <summary>Tracks whether a state has been emitted.</summary>
        private bool _hasValue;

        /// <summary>Stores the last emitted state.</summary>
        private bool _value;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask DisposeAsync()
        {
            Detach();
            return ValueTask.CompletedTask;
        }

        /// <summary>Attaches lifecycle handlers, emits the initial state and then delivers the queued states.</summary>
        /// <returns>A value task that represents the initial notification.</returns>
        internal async ValueTask InitializeAsync()
        {
            server.StartedAsync += OnStartedAsync;
            server.StoppedAsync += OnStoppedAsync;
            try
            {
                await PublishAsync(server.IsStarted).ConfigureAwait(false);
            }
            catch
            {
                Detach();
                throw;
            }

            _ = DeliverAsync();
        }

        /// <summary>Publishes one distinct lifecycle state.</summary>
        /// <param name="value">The lifecycle state.</param>
        /// <returns>A value task that represents the notification.</returns>
        internal async ValueTask PublishAsync(bool value)
        {
            if (Volatile.Read(ref _disposed) != 0 || (_hasValue && _value == value))
            {
                return;
            }

            _hasValue = true;
            _value = value;
            await observer.OnNextAsync(value, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Delivers the queued states in order until the subscription ends.</summary>
        /// <returns>A task that represents the delivery.</returns>
        private async Task DeliverAsync()
        {
            try
            {
                while (await _states.Reader.WaitToReadAsync(CancellationToken.None).ConfigureAwait(false))
                {
                    while (_states.Reader.TryRead(out var state))
                    {
                        await PublishAsync(state).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception exception)
            {
                Detach();
                await observer.OnCompletedAsync(ReactiveUI.Primitives.Result.Failure(exception)).ConfigureAwait(false);
            }
        }

        /// <summary>Removes the handlers and ends the queue.</summary>
        private void Detach()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            server.StartedAsync -= OnStartedAsync;
            server.StoppedAsync -= OnStoppedAsync;
            _ = _states.Writer.TryComplete();
        }

        /// <summary>Queues the started state.</summary>
        /// <param name="_">The unused event arguments.</param>
        /// <returns>A completed task.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Task OnStartedAsync(EventArgs _) => QueueAsync(true);

        /// <summary>Queues the stopped state.</summary>
        /// <param name="_">The unused event arguments.</param>
        /// <returns>A completed task.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Task OnStoppedAsync(EventArgs _) => QueueAsync(false);

        /// <summary>Queues a state.</summary>
        /// <param name="value">The lifecycle state.</param>
        /// <returns>A completed task.</returns>
        private Task QueueAsync(bool value)
        {
            _ = _states.Writer.TryWrite(value);
            return Task.CompletedTask;
        }
    }
}
