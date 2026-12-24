// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides paired cold reactive wrappers for every resilient MQTT client operation.</summary>
public static class ResilientMqttClientOperationExtensions
{
    /// <summary>Provides direct reactive resilient-client operations.</summary>
    /// <param name="client">The resilient MQTT client.</param>
    extension(IResilientMqttClient client)
    {
        /// <summary>Enqueues an application message when subscribed.</summary>
        /// <param name="message">The application message.</param>
        /// <returns>A cold enqueue operation. Disposing the subscription does not withdraw the message.</returns>
        public IObservable<RxUnit> Enqueue(MqttApplicationMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            return FromUncancelableTask(() => client.EnqueueAsync(message));
        }

        /// <summary>Enqueues a resilient application message when subscribed.</summary>
        /// <param name="message">The resilient application message.</param>
        /// <returns>A cold enqueue operation. Disposing the subscription does not withdraw the message.</returns>
        public IObservable<RxUnit> Enqueue(ResilientMqttApplicationMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            return FromUncancelableTask(() => client.EnqueueAsync(message));
        }

        /// <summary>Enqueues an application message through an asynchronous observable.</summary>
        /// <param name="message">The application message.</param>
        /// <returns>A cold asynchronous enqueue operation. Disposing the subscription does not withdraw the message.</returns>
        public IObservableAsync<RxUnit> ObserveEnqueue(MqttApplicationMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            return FromUncancelableTaskSignal(() => client.EnqueueAsync(message));
        }

        /// <summary>Enqueues a resilient application message through an asynchronous observable.</summary>
        /// <param name="message">The resilient application message.</param>
        /// <returns>A cold asynchronous enqueue operation. Disposing the subscription does not withdraw the message.</returns>
        public IObservableAsync<RxUnit> ObserveEnqueue(ResilientMqttApplicationMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            return FromUncancelableTaskSignal(() => client.EnqueueAsync(message));
        }

        /// <summary>Sends a ping when subscribed.</summary>
        /// <returns>A cold ping operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Ping() => FromTask(client.PingAsync);

        /// <summary>Sends a ping through an asynchronous observable.</summary>
        /// <returns>A cold asynchronous ping operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObservePing() => FromTaskSignal(client.PingAsync);

        /// <summary>Starts the resilient client with prebuilt options.</summary>
        /// <param name="options">The resilient-client options.</param>
        /// <returns>A cold start operation.</returns>
        public IObservable<RxUnit> Start(ResilientMqttClientOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return FromTask(cancellationToken => client.StartAsync(options, cancellationToken));
        }

        /// <summary>Starts the resilient client with fluent option configuration.</summary>
        /// <param name="configure">Configures the resilient-client options.</param>
        /// <returns>A cold start operation.</returns>
        public IObservable<RxUnit> Start(Action<ResilientMqttClientOptionsBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            var builder = new ResilientMqttClientOptionsBuilder();
            configure(builder);
            return client.Start(builder.Build());
        }

        /// <summary>Starts the resilient client asynchronously with prebuilt options.</summary>
        /// <param name="options">The resilient-client options.</param>
        /// <returns>A cold asynchronous start operation.</returns>
        public IObservableAsync<RxUnit> ObserveStart(ResilientMqttClientOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return FromTaskSignal(cancellationToken => client.StartAsync(options, cancellationToken));
        }

        /// <summary>Starts the resilient client asynchronously with fluent option configuration.</summary>
        /// <param name="configure">Configures the resilient-client options.</param>
        /// <returns>A cold asynchronous start operation.</returns>
        public IObservableAsync<RxUnit> ObserveStart(Action<ResilientMqttClientOptionsBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            var builder = new ResilientMqttClientOptionsBuilder();
            configure(builder);
            return client.ObserveStart(builder.Build());
        }

        /// <summary>Stops the resilient client with a clean disconnect.</summary>
        /// <returns>A cold stop operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Stop() => client.Stop(true);

        /// <summary>Stops the resilient client.</summary>
        /// <param name="cleanDisconnect">Whether to perform a clean MQTT disconnect.</param>
        /// <returns>A cold stop operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Stop(bool cleanDisconnect) =>
            FromTask(cancellationToken => client.StopAsync(cleanDisconnect, cancellationToken));

        /// <summary>Stops the resilient client with a custom DISCONNECT packet.</summary>
        /// <param name="options">The reason and MQTT 5 properties of the packet.</param>
        /// <returns>A cold stop operation.</returns>
        public IObservable<RxUnit> Stop(MqttClientDisconnectOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return FromTask(cancellationToken => client.StopAsync(options, cancellationToken));
        }

        /// <summary>Stops the resilient client with a fluently configured DISCONNECT packet.</summary>
        /// <param name="configure">Configures the packet.</param>
        /// <returns>A cold stop operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Stop(Action<MqttClientDisconnectOptionsBuilder> configure) => client.Stop(CreateDisconnectOptions(configure));

        /// <summary>Stops the resilient client asynchronously with a clean disconnect.</summary>
        /// <returns>A cold asynchronous stop operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveStop() => client.ObserveStop(true);

        /// <summary>Stops the resilient client asynchronously.</summary>
        /// <param name="cleanDisconnect">Whether to perform a clean MQTT disconnect.</param>
        /// <returns>A cold asynchronous stop operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveStop(bool cleanDisconnect) =>
            FromTaskSignal(cancellationToken => client.StopAsync(cleanDisconnect, cancellationToken));

        /// <summary>Stops the resilient client asynchronously with a custom DISCONNECT packet.</summary>
        /// <param name="options">The reason and MQTT 5 properties of the packet.</param>
        /// <returns>A cold asynchronous stop operation.</returns>
        public IObservableAsync<RxUnit> ObserveStop(MqttClientDisconnectOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return FromTaskSignal(cancellationToken => client.StopAsync(options, cancellationToken));
        }

        /// <summary>Stops the resilient client asynchronously with a fluently configured DISCONNECT packet.</summary>
        /// <param name="configure">Configures the packet.</param>
        /// <returns>A cold asynchronous stop operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveStop(Action<MqttClientDisconnectOptionsBuilder> configure) => client.ObserveStop(CreateDisconnectOptions(configure));

        /// <summary>Subscribes the resilient client when subscribed.</summary>
        /// <param name="topicFilters">The topic filters.</param>
        /// <returns>A cold subscribe operation.</returns>
        public IObservable<RxUnit> Subscribe(IEnumerable<MqttTopicFilter> topicFilters)
        {
            ArgumentNullException.ThrowIfNull(topicFilters);
            return FromTask(cancellationToken => client.SubscribeAsync(topicFilters, cancellationToken));
        }

        /// <summary>Subscribes the resilient client with a complete packet configuration when subscribed.</summary>
        /// <param name="options">The subscribe options.</param>
        /// <returns>A cold subscribe operation.</returns>
        public IObservable<RxUnit> Subscribe(MqttClientSubscribeOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return FromTask(cancellationToken => client.SubscribeAsync(options, cancellationToken));
        }

        /// <summary>Subscribes the resilient client with a fluently configured packet when subscribed.</summary>
        /// <param name="configure">Configures the subscribe options.</param>
        /// <returns>A cold subscribe operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Subscribe(Action<MqttClientSubscribeOptionsBuilder> configure) => client.Subscribe(CreateSubscribeOptions(configure));

        /// <summary>Subscribes the resilient client through an asynchronous observable.</summary>
        /// <param name="topicFilters">The topic filters.</param>
        /// <returns>A cold asynchronous subscribe operation.</returns>
        public IObservableAsync<RxUnit> ObserveSubscribe(IEnumerable<MqttTopicFilter> topicFilters)
        {
            ArgumentNullException.ThrowIfNull(topicFilters);
            return FromTaskSignal(cancellationToken => client.SubscribeAsync(topicFilters, cancellationToken));
        }

        /// <summary>Subscribes the resilient client with a complete packet configuration through an asynchronous observable.</summary>
        /// <param name="options">The subscribe options.</param>
        /// <returns>A cold asynchronous subscribe operation.</returns>
        public IObservableAsync<RxUnit> ObserveSubscribe(MqttClientSubscribeOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return FromTaskSignal(cancellationToken => client.SubscribeAsync(options, cancellationToken));
        }

        /// <summary>Subscribes the resilient client with a fluently configured packet through an asynchronous observable.</summary>
        /// <param name="configure">Configures the subscribe options.</param>
        /// <returns>A cold asynchronous subscribe operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveSubscribe(Action<MqttClientSubscribeOptionsBuilder> configure) => client.ObserveSubscribe(CreateSubscribeOptions(configure));

        /// <summary>Unsubscribes the resilient client when subscribed.</summary>
        /// <param name="topics">The topic names.</param>
        /// <returns>A cold unsubscribe operation.</returns>
        public IObservable<RxUnit> Unsubscribe(IEnumerable<string> topics)
        {
            ArgumentNullException.ThrowIfNull(topics);
            return FromTask(cancellationToken => client.UnsubscribeAsync(topics, cancellationToken));
        }

        /// <summary>Unsubscribes the resilient client with a complete packet configuration when subscribed.</summary>
        /// <param name="options">The unsubscribe options.</param>
        /// <returns>A cold unsubscribe operation.</returns>
        public IObservable<RxUnit> Unsubscribe(MqttClientUnsubscribeOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return FromTask(cancellationToken => client.UnsubscribeAsync(options, cancellationToken));
        }

        /// <summary>Unsubscribes the resilient client with a fluently configured packet when subscribed.</summary>
        /// <param name="configure">Configures the unsubscribe options.</param>
        /// <returns>A cold unsubscribe operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Unsubscribe(Action<MqttClientUnsubscribeOptionsBuilder> configure) => client.Unsubscribe(CreateUnsubscribeOptions(configure));

        /// <summary>Unsubscribes the resilient client through an asynchronous observable.</summary>
        /// <param name="topics">The topic names.</param>
        /// <returns>A cold asynchronous unsubscribe operation.</returns>
        public IObservableAsync<RxUnit> ObserveUnsubscribe(IEnumerable<string> topics)
        {
            ArgumentNullException.ThrowIfNull(topics);
            return FromTaskSignal(cancellationToken => client.UnsubscribeAsync(topics, cancellationToken));
        }

        /// <summary>Unsubscribes the resilient client with a complete packet configuration through an asynchronous observable.</summary>
        /// <param name="options">The unsubscribe options.</param>
        /// <returns>A cold asynchronous unsubscribe operation.</returns>
        public IObservableAsync<RxUnit> ObserveUnsubscribe(MqttClientUnsubscribeOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return FromTaskSignal(cancellationToken => client.UnsubscribeAsync(options, cancellationToken));
        }

        /// <summary>Unsubscribes the resilient client with a fluently configured packet through an asynchronous observable.</summary>
        /// <param name="configure">Configures the unsubscribe options.</param>
        /// <returns>A cold asynchronous unsubscribe operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveUnsubscribe(Action<MqttClientUnsubscribeOptionsBuilder> configure) => client.ObserveUnsubscribe(CreateUnsubscribeOptions(configure));
    }

    /// <summary>Creates DISCONNECT options from a fluent configuration.</summary>
    /// <param name="configure">Configures the options.</param>
    /// <returns>The options.</returns>
    private static MqttClientDisconnectOptions CreateDisconnectOptions(Action<MqttClientDisconnectOptionsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new MqttClientDisconnectOptionsBuilder();
        configure(builder);
        return builder.Build();
    }

    /// <summary>Creates subscribe options from a fluent configuration.</summary>
    /// <param name="configure">Configures the options.</param>
    /// <returns>The options.</returns>
    private static MqttClientSubscribeOptions CreateSubscribeOptions(Action<MqttClientSubscribeOptionsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new MqttClientSubscribeOptionsBuilder();
        configure(builder);
        return builder.Build();
    }

    /// <summary>Creates unsubscribe options from a fluent configuration.</summary>
    /// <param name="configure">Configures the options.</param>
    /// <returns>The options.</returns>
    private static MqttClientUnsubscribeOptions CreateUnsubscribeOptions(Action<MqttClientUnsubscribeOptionsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new MqttClientUnsubscribeOptionsBuilder();
        configure(builder);
        return builder.Build();
    }

    /// <summary>Wraps a task that cannot be canceled as a cold observable operation.</summary>
    /// <param name="operation">The task factory.</param>
    /// <returns>A cold observable operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<RxUnit> FromUncancelableTask(Func<Task> operation) => FromTask(_ => operation());

    /// <summary>Wraps a task as a cold observable operation.</summary>
    /// <param name="operation">The task factory.</param>
    /// <returns>A cold observable operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<RxUnit> FromTask(Func<CancellationToken, Task> operation) => Signal.FromAsync(async cancellationToken =>
    {
        await operation(cancellationToken).ConfigureAwait(false);
        return RxUnit.Default;
    });

    /// <summary>Wraps a task that cannot be canceled as a cold asynchronous observable operation.</summary>
    /// <param name="operation">The task factory.</param>
    /// <returns>A cold asynchronous observable operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservableAsync<RxUnit> FromUncancelableTaskSignal(Func<Task> operation) => FromTaskSignal(_ => operation());

    /// <summary>Wraps a task as a cold asynchronous observable operation.</summary>
    /// <param name="operation">The task factory.</param>
    /// <returns>A cold asynchronous observable operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservableAsync<RxUnit> FromTaskSignal(Func<CancellationToken, Task> operation) =>
        SignalAsync.FromAsync(async cancellationToken =>
        {
            await operation(cancellationToken).ConfigureAwait(false);
            return RxUnit.Default;
        });
}
