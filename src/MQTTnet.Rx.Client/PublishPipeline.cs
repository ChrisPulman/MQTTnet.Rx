// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Publishes each message of a sequence once through the latest client of another sequence.</summary>
internal static class PublishPipeline
{
    /// <summary>Publishes through raw clients.</summary>
    private static readonly PublishTarget<IMqttClient, MqttClientPublishResult> RawTarget = new(
        static async (client, message, cancellationToken) =>
            await client.PublishAsync(message, cancellationToken).ConfigureAwait(false),
        MqttClientConnector.GetReceiveMaximum,
        static client => client.IsConnected,
        static (_, exception) => new(null, MqttClientPublishReasonCode.UnspecifiedError, exception.Message, []),
        null);

    /// <summary>Queues messages in resilient clients.</summary>
    private static readonly PublishTarget<IResilientMqttClient, ApplicationMessageProcessedEventArgs> ResilientTarget = new(
        static async (client, message, _) =>
        {
            await client.EnqueueAsync(message).ConfigureAwait(false);
            return null;
        },
        static _ => int.MaxValue,
        static client => client.IsStarted,
        static (message, exception) => new(new() { ApplicationMessage = message }, exception),
        static client => client.ApplicationMessageProcessed);

    /// <summary>Publishes messages and ends the sequence with the first failure.</summary>
    /// <param name="clients">The clients.</param>
    /// <param name="messages">Create the messages.</param>
    /// <param name="maxInFlight">The largest number of messages that are published at the same time.</param>
    /// <returns>The publish results.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<MqttClientPublishResult> Publish(
        IObservable<IMqttClient> clients,
        IObservable<Func<MqttApplicationMessage>> messages,
        int maxInFlight) =>
        Signal.Create<MqttClientPublishResult>(observer =>
            new PublishSubscription<IMqttClient, MqttClientPublishResult>(RawTarget, observer, maxInFlight, null)
                .Start(clients, messages));

    /// <summary>Publishes messages and repeats what failed.</summary>
    /// <param name="clients">The clients.</param>
    /// <param name="messages">Create the messages.</param>
    /// <param name="timeProvider">The time source for the retries.</param>
    /// <returns>The publish results.</returns>
    /// <remarks>A message that a connected client cannot publish yields a result with
    /// <see cref="MqttClientPublishReasonCode.UnspecifiedError"/> after a few attempts.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<MqttClientPublishResult> PublishWithRetry(
        IObservable<IMqttClient> clients,
        IObservable<Func<MqttApplicationMessage>> messages,
        TimeProvider timeProvider) =>
        Signal.Create<MqttClientPublishResult>(observer =>
            new PublishSubscription<IMqttClient, MqttClientPublishResult>(RawTarget, observer, int.MaxValue, timeProvider)
                .Start(clients.Retry(timeProvider), messages.Retry(timeProvider)));

    /// <summary>Queues messages in resilient clients and ends the sequence with the first failure.</summary>
    /// <param name="clients">The clients.</param>
    /// <param name="messages">Create the messages.</param>
    /// <returns>The processed messages of the first client.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<ApplicationMessageProcessedEventArgs> Enqueue(
        IObservable<IResilientMqttClient> clients,
        IObservable<Func<MqttApplicationMessage>> messages) =>
        EnqueueCore(clients, messages, null);

    /// <summary>Queues messages in resilient clients and repeats what failed.</summary>
    /// <param name="clients">The clients.</param>
    /// <param name="messages">Create the messages.</param>
    /// <param name="timeProvider">The time source for the retries.</param>
    /// <returns>The processed messages of the first client.</returns>
    /// <remarks>A message that a started client does not accept yields a processed message with the exception after a
    /// few attempts.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<ApplicationMessageProcessedEventArgs> EnqueueWithRetry(
        IObservable<IResilientMqttClient> clients,
        IObservable<Func<MqttApplicationMessage>> messages,
        TimeProvider timeProvider) =>
        EnqueueCore(clients.Retry(timeProvider), messages.Retry(timeProvider), timeProvider);

    /// <summary>Queues messages in resilient clients and observes what the first client processed.</summary>
    /// <param name="clients">The clients.</param>
    /// <param name="messages">Create the messages.</param>
    /// <param name="retryClock">The time source for the retries, or <see langword="null"/> to fail.</param>
    /// <returns>The processed messages of the first client.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<ApplicationMessageProcessedEventArgs> EnqueueCore(
        IObservable<IResilientMqttClient> clients,
        IObservable<Func<MqttApplicationMessage>> messages,
        TimeProvider? retryClock) =>
        Signal.Create<ApplicationMessageProcessedEventArgs>(observer =>
            new PublishSubscription<IResilientMqttClient, ApplicationMessageProcessedEventArgs>(
                ResilientTarget,
                observer,
                int.MaxValue,
                retryClock).Start(clients, messages));
}
