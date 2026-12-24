// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Async;
using ReactiveUI.Primitives.Async.Disposables;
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

/// <summary>Controls when received messages are acknowledged to the broker.</summary>
/// <remarks>
/// Without these operators MQTTnet acknowledges a message as soon as the synchronous observers return, so work that
/// continues later can lose the message. A message has one acknowledgement. When several observers share a client, let
/// exactly one of them acknowledge a message.
/// Apply these operators directly to the received messages. Operators that queue messages, such as <c>ToSignal</c>, let
/// MQTTnet acknowledge the message early unless <c>WithManualAcknowledge</c> comes first.
/// </remarks>
public static class AcknowledgementExtensions
{
    /// <summary>Provides acknowledgement operators for received messages.</summary>
    /// <param name="source">The received messages.</param>
    extension(IObservable<MqttApplicationMessageReceivedEventArgs> source)
    {
        /// <summary>Leaves the acknowledgement of each message to the application.</summary>
        /// <returns>The messages. Acknowledge each of them exactly once, for example with <c>Acknowledge</c>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttApplicationMessageReceivedEventArgs> WithManualAcknowledge() =>
            source.Select(DisableAutoAcknowledge);

        /// <summary>Processes messages one after another and acknowledges each message that was processed.</summary>
        /// <param name="process">Processes one message.</param>
        /// <returns>
        /// The outcome of each message. A failed message stays unacknowledged, so that the broker delivers it again when
        /// the client resumes its session.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttAcknowledgeResult> AcknowledgeAfter(
            Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process) =>
            source.WithManualAcknowledge().ToSignal().AcknowledgeAfter(process).ToObservable();

        /// <summary>Processes messages one after another and acknowledges each message with its outcome.</summary>
        /// <param name="process">Processes one message.</param>
        /// <param name="failureReasonCode">
        /// The reason code for a failed message. The broker does not deliver a refused message again. MQTT 3.1.1 has no
        /// reason codes, so the broker then regards the message as delivered.
        /// </param>
        /// <returns>The outcome of each message.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttAcknowledgeResult> AcknowledgeAfter(
            Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process,
            MqttApplicationMessageReceivedReasonCode failureReasonCode) =>
            source.WithManualAcknowledge().ToSignal().AcknowledgeAfter(process, failureReasonCode).ToObservable();
    }

    /// <summary>Provides acknowledgement operators for asynchronously received messages.</summary>
    /// <param name="source">The received messages.</param>
    extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source)
    {
        /// <summary>Leaves the acknowledgement of each message to the application.</summary>
        /// <returns>The messages. Acknowledge each of them exactly once, for example with <c>Acknowledge</c>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WithManualAcknowledge() =>
            source.Select(DisableAutoAcknowledge);

        /// <summary>Processes messages one after another and acknowledges each message that was processed.</summary>
        /// <param name="process">Processes one message.</param>
        /// <returns>
        /// The outcome of each message. A failed message stays unacknowledged, so that the broker delivers it again when
        /// the client resumes its session.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttAcknowledgeResult> AcknowledgeAfter(
            Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process) =>
            ProcessMessages(source, process, null);

        /// <summary>Processes messages one after another and acknowledges each message with its outcome.</summary>
        /// <param name="process">Processes one message.</param>
        /// <param name="failureReasonCode">
        /// The reason code for a failed message. The broker does not deliver a refused message again. MQTT 3.1.1 has no
        /// reason codes, so the broker then regards the message as delivered.
        /// </param>
        /// <returns>The outcome of each message.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttAcknowledgeResult> AcknowledgeAfter(
            Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process,
            MqttApplicationMessageReceivedReasonCode failureReasonCode) =>
            ProcessMessages(source, process, failureReasonCode);
    }

    /// <summary>Provides acknowledgement operations for one received message.</summary>
    /// <param name="args">The received message.</param>
    extension(MqttApplicationMessageReceivedEventArgs args)
    {
        /// <summary>Acknowledges the message.</summary>
        /// <returns>A value when the acknowledgement has been sent.</returns>
        /// <remarks>Call <c>WithManualAcknowledge</c> on the message sequence first.</remarks>
        public IObservable<RxUnit> Acknowledge()
        {
            ArgumentNullException.ThrowIfNull(args);
            return Signal.FromAsync(async cancellationToken =>
            {
                await args.AcknowledgeAsync(cancellationToken).ConfigureAwait(false);
                return RxUnit.Default;
            });
        }

        /// <summary>Acknowledges the message asynchronously.</summary>
        /// <returns>A value when the acknowledgement has been sent.</returns>
        /// <remarks>Call <c>WithManualAcknowledge</c> on the message sequence first.</remarks>
        public IObservableAsync<RxUnit> ObserveAcknowledge()
        {
            ArgumentNullException.ThrowIfNull(args);
            return CreateObservable.FromAsyncTask(args.AcknowledgeAsync);
        }

        /// <summary>Refuses the message with a negative acknowledgement.</summary>
        /// <param name="reasonCode">The reason code. Brokers receive it only with MQTT 5.</param>
        /// <param name="reason">The description of the reason, or <see langword="null"/>.</param>
        /// <returns>A value when the acknowledgement has been sent.</returns>
        /// <remarks>Call <c>WithManualAcknowledge</c> on the message sequence first.</remarks>
        public IObservable<RxUnit> Reject(MqttApplicationMessageReceivedReasonCode reasonCode, string? reason)
        {
            ArgumentNullException.ThrowIfNull(args);
            return Signal.FromAsync(async cancellationToken =>
            {
                await RejectAsync(args, reasonCode, reason, cancellationToken).ConfigureAwait(false);
                return RxUnit.Default;
            });
        }

        /// <summary>Refuses the message with a negative acknowledgement asynchronously.</summary>
        /// <param name="reasonCode">The reason code. Brokers receive it only with MQTT 5.</param>
        /// <param name="reason">The description of the reason, or <see langword="null"/>.</param>
        /// <returns>A value when the acknowledgement has been sent.</returns>
        /// <remarks>Call <c>WithManualAcknowledge</c> on the message sequence first.</remarks>
        public IObservableAsync<RxUnit> ObserveReject(
            MqttApplicationMessageReceivedReasonCode reasonCode,
            string? reason)
        {
            ArgumentNullException.ThrowIfNull(args);
            return CreateObservable.FromAsyncTask(
                cancellationToken => RejectAsync(args, reasonCode, reason, cancellationToken));
        }
    }

    /// <summary>Leaves the acknowledgement of a message to the application.</summary>
    /// <param name="args">The received message.</param>
    /// <returns>The same message.</returns>
    private static MqttApplicationMessageReceivedEventArgs DisableAutoAcknowledge(
        MqttApplicationMessageReceivedEventArgs args)
    {
        args.AutoAcknowledge = false;
        return args;
    }

    /// <summary>Sends a negative acknowledgement.</summary>
    /// <param name="args">The received message.</param>
    /// <param name="reasonCode">The reason code.</param>
    /// <param name="reason">The description of the reason.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>The task that completes when the acknowledgement has been sent.</returns>
    private static Task RejectAsync(
        MqttApplicationMessageReceivedEventArgs args,
        MqttApplicationMessageReceivedReasonCode reasonCode,
        string? reason,
        CancellationToken cancellationToken)
    {
        args.ReasonCode = reasonCode;
        args.ResponseReasonString = reason;
        return args.AcknowledgeAsync(cancellationToken);
    }

    /// <summary>Processes messages one after another until the subscription is disposed.</summary>
    /// <param name="source">The received messages.</param>
    /// <param name="process">Processes one message.</param>
    /// <param name="failureReasonCode">The reason code for failed messages, or null to leave them unacknowledged.</param>
    /// <returns>The outcome of each message.</returns>
    private static IObservableAsync<MqttAcknowledgeResult> ProcessMessages(
        IObservableAsync<MqttApplicationMessageReceivedEventArgs> source,
        Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process,
        MqttApplicationMessageReceivedReasonCode? failureReasonCode)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(process);
        return SignalAsync.Create<MqttAcknowledgeResult>(async (observer, cancellationToken) =>
        {
            var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var stoppingToken = stopping.Token;
            var subscription = await source.SubscribeAsync(
                new SerializingObserverAsync<MqttApplicationMessageReceivedEventArgs, MqttAcknowledgeResult>(
                    observer,
                    (args, _) => ProcessMessageAsync(args, process, failureReasonCode, stoppingToken)),
                cancellationToken).ConfigureAwait(false);
            return DisposableAsync.Create(
                (stopping, subscription),
                static async state =>
                {
                    await state.stopping.CancelAsync().ConfigureAwait(false);
                    state.stopping.Dispose();
                    await state.subscription.DisposeAsync().ConfigureAwait(false);
                });
        });
    }

    /// <summary>Processes and acknowledges one message.</summary>
    /// <param name="args">The received message.</param>
    /// <param name="process">Processes the message.</param>
    /// <param name="failureReasonCode">The reason code for a failed message, or null to leave it unacknowledged.</param>
    /// <param name="cancellationToken">The token that cancels processing.</param>
    /// <returns>The outcome.</returns>
    private static async ValueTask<MqttAcknowledgeResult> ProcessMessageAsync(
        MqttApplicationMessageReceivedEventArgs args,
        Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process,
        MqttApplicationMessageReceivedReasonCode? failureReasonCode,
        CancellationToken cancellationToken)
    {
        args.AutoAcknowledge = false;
        Exception? error = null;
        try
        {
            await process(args, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            error = exception;
            if (failureReasonCode is not { } reasonCode || cancellationToken.IsCancellationRequested)
            {
                args.ProcessingFailed = true;
                return new(args, false, exception);
            }

            args.ReasonCode = reasonCode;
        }

        try
        {
            await args.AcknowledgeAsync(cancellationToken).ConfigureAwait(false);
            return new(args, true, error);
        }
        catch (Exception exception)
        {
            return new(args, false, error ?? exception);
        }
    }
}
