// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Provides continuous views of the state of a broker.</summary>
/// <remarks>The broker never waits for an observer of these sequences.</remarks>
public static class MqttServerMonitoringExtensions
{
    /// <summary>Provides state views for an MQTT server.</summary>
    /// <param name="server">The observed server.</param>
    extension(MqttServer server)
    {
        /// <summary>Observes the connected clients.</summary>
        /// <returns>A cold sequence that emits the current clients and a new list after every connection change.</returns>
        /// <remarks>
        /// The list is empty while the broker is stopped. Changes that happen while an observer handles a list are
        /// combined into the next one.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IReadOnlyList<MqttClientStatusProperties>> ClientsChanges() =>
            Track(server, static value => new ConnectedClientTracker(value));

        /// <summary>Observes the connected clients asynchronously.</summary>
        /// <returns>
        /// A cold asynchronous sequence that emits the current clients and a new list after every connection change.
        /// </returns>
        /// <remarks>
        /// The list is empty while the broker is stopped. Changes that happen while an observer handles a list are
        /// combined into the next one.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IReadOnlyList<MqttClientStatusProperties>> ObserveClientsChanges() =>
            TrackAsync(server, static value => new ConnectedClientTracker(value));

        /// <summary>Observes the topic filters of every session.</summary>
        /// <returns>
        /// A cold sequence that emits the topic filters by client identifier. It starts with an empty dictionary and
        /// continues after every change.
        /// </returns>
        /// <remarks>
        /// The broker cannot be asked for its subscriptions, so the sequence knows only those made after it was
        /// subscribed. Subscribe it in <see cref="MqttServerLifetimeOptions.ConfigureBeforeStart"/> to see all of them.
        /// Sessions without topic filters are not included.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>> SubscriptionsChanges() =>
            Track(server, static value => new SubscriptionTracker(value));

        /// <summary>Observes the topic filters of every session asynchronously.</summary>
        /// <returns>
        /// A cold asynchronous sequence that emits the topic filters by client identifier. It starts with an empty
        /// dictionary and continues after every change.
        /// </returns>
        /// <remarks>
        /// The broker cannot be asked for its subscriptions, so the sequence knows only those made after it was
        /// subscribed. Sessions without topic filters are not included.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>> ObserveSubscriptionsChanges() =>
            TrackAsync(server, static value => new SubscriptionTracker(value));

        /// <summary>Observes the load of the broker.</summary>
        /// <param name="interval">The time between two reads.</param>
        /// <returns>A cold sequence that emits the current load at once and then after every interval.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttServerStatistics> Statistics(TimeSpan interval) =>
            server.Statistics(interval, TimeProvider.System);

        /// <summary>Observes the load of the broker.</summary>
        /// <param name="interval">The time between two reads.</param>
        /// <param name="timeProvider">Provides the timer.</param>
        /// <returns>A cold sequence that emits the current load at once and then after every interval.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        public IObservable<MqttServerStatistics> Statistics(TimeSpan interval, TimeProvider timeProvider)
        {
            ValidatePolling(server, interval, timeProvider);
            return SignalFactory.FromAsyncEnumerable(PollAsync(server, interval, timeProvider, CancellationToken.None));
        }

        /// <summary>Observes the load of the broker asynchronously.</summary>
        /// <param name="interval">The time between two reads.</param>
        /// <returns>A cold asynchronous sequence that emits the current load at once and then after every interval.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttServerStatistics> ObserveStatistics(TimeSpan interval) =>
            server.ObserveStatistics(interval, TimeProvider.System);

        /// <summary>Observes the load of the broker asynchronously.</summary>
        /// <param name="interval">The time between two reads.</param>
        /// <param name="timeProvider">Provides the timer.</param>
        /// <returns>A cold asynchronous sequence that emits the current load at once and then after every interval.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
        public IObservableAsync<MqttServerStatistics> ObserveStatistics(TimeSpan interval, TimeProvider timeProvider)
        {
            ValidatePolling(server, interval, timeProvider);
            return SignalAsync.FromAsyncEnumerable(PollAsync(server, interval, timeProvider, CancellationToken.None));
        }
    }

    /// <summary>Reads the load repeatedly.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="interval">The time between two reads.</param>
    /// <param name="timeProvider">Provides the timer.</param>
    /// <param name="cancellationToken">Ends the sequence.</param>
    /// <returns>The loads.</returns>
    private static async IAsyncEnumerable<MqttServerStatistics> PollAsync(
        MqttServer server,
        TimeSpan interval,
        TimeProvider timeProvider,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(interval, timeProvider);
        while (true)
        {
            yield return await BrokerStatusReader.ReadStatisticsAsync(server).ConfigureAwait(false);
            _ = await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Creates a tracker for every subscription.</summary>
    /// <typeparam name="T">The snapshot type.</typeparam>
    /// <param name="server">The broker.</param>
    /// <param name="createTracker">Creates the tracker.</param>
    /// <returns>A cold sequence of snapshots.</returns>
    private static IObservable<T> Track<T>(MqttServer server, Func<MqttServer, IServerTracker<T>> createTracker)
    {
        ArgumentNullException.ThrowIfNull(server);
        return SignalFactory.Create<T>(observer =>
        {
            var tracker = createTracker(server);
            var reading = SignalFactory.FromAsyncEnumerable(tracker.ReadAsync(CancellationToken.None)).Subscribe(observer);
            return new MultipleDisposable(reading, tracker);
        });
    }

    /// <summary>Creates a tracker for every asynchronous subscription.</summary>
    /// <typeparam name="T">The snapshot type.</typeparam>
    /// <param name="server">The broker.</param>
    /// <param name="createTracker">Creates the tracker.</param>
    /// <returns>A cold asynchronous sequence of snapshots.</returns>
    private static IObservableAsync<T> TrackAsync<T>(MqttServer server, Func<MqttServer, IServerTracker<T>> createTracker)
    {
        ArgumentNullException.ThrowIfNull(server);
        return SignalAsync.Create<T>(async (observer, cancellationToken) =>
        {
            var tracker = createTracker(server);
            var reading = await SignalAsync.FromAsyncEnumerable(tracker.ReadAsync(CancellationToken.None))
                .SubscribeAsync(observer, cancellationToken)
                .ConfigureAwait(false);
            return DisposableAsync.Create(
                (reading, tracker),
                static state =>
                {
                    state.tracker.Dispose();
                    return state.reading.DisposeAsync();
                });
        });
    }

    /// <summary>Checks the arguments of a polling sequence.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="interval">The time between two reads.</param>
    /// <param name="timeProvider">Provides the timer.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
    private static void ValidatePolling(MqttServer server, TimeSpan interval, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(timeProvider);
    }
}
