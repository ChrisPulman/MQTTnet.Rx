// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Mitsubishi.Reactive;
#else
namespace MQTTnet.Rx.Mitsubishi;
#endif

/// <summary>Provides MQTT bridges for Mitsubishi logical-tag bulk operations.</summary>
public static class MitsubishiBulkMqttExtensions
{
    /// <summary>Formats values for overloads without a caller-supplied formatter.</summary>
    private static readonly Func<LogicalTagValue, string> DefaultFormatter = FormatReadValue;

    /// <summary>Provides Mitsubishi logical-tag bulk bridges for MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Publishes observed Mitsubishi logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The MQTT publish results.</returns>
        /// <remarks>A value the PLC did not deliver is written to the trace listeners and is not published.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> PublishMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            params string[] tagNames) =>
            client.PublishMitsubishiTags(topic, logicalTags, DefaultFormatter, tagNames);

        /// <summary>Publishes observed Mitsubishi logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="payloadFormatter">Formats each logical tag value. A value it rejects is written to the trace listeners
        /// and is not published.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            Func<LogicalTagValue, string> payloadFormatter,
            params string[] tagNames)
        {
            ValidatePublish(client, topic, logicalTags, payloadFormatter, tagNames);
            return client.PublishMessage(MitsubishiBridgeMessages.Create(logicalTags.ObserveMany(tagNames), topic, payloadFormatter));
        }

        /// <summary>Writes MQTT payloads to multiple Mitsubishi logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="onError">Receives source and conversion failures and one failure for every logical tag that was not
        /// written, or <see langword="null"/> to write them to the trace listeners.</param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        public IDisposable SubscribeMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken)
        {
            ValidateSubscribe(client, topic, logicalTags, payloadParser);
            var observer = new MitsubishiBulkWriteObserver(logicalTags, payloadParser, onError, cancellationToken);
            observer.Attach(client.SubscribeToNewMessages(topic).Subscribe(observer));
            return observer;
        }
    }

    /// <summary>Provides Mitsubishi logical-tag bulk bridges for resilient MQTT client sequences.</summary>
    /// <param name="client">The resilient MQTT client sequence.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Publishes observed Mitsubishi logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        /// <remarks>A value the PLC did not deliver is written to the trace listeners and is not published.</remarks>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            params string[] tagNames)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(logicalTags);
            ValidateNames(tagNames);
            return client.PublishMessage(MitsubishiBridgeMessages.Create(logicalTags.ObserveMany(tagNames), topic, DefaultFormatter));
        }

        /// <summary>Publishes observed Mitsubishi logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="payloadFormatter">Formats each logical tag value. A value it rejects is written to the trace listeners
        /// and is not published.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            Func<LogicalTagValue, string> payloadFormatter,
            params string[] tagNames)
        {
            ValidatePublish(client, topic, logicalTags, payloadFormatter, tagNames);
            return client.PublishMessage(MitsubishiBridgeMessages.Create(logicalTags.ObserveMany(tagNames), topic, payloadFormatter));
        }

        /// <summary>Writes MQTT payloads to multiple Mitsubishi logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="onError">Receives source and conversion failures and one failure for every logical tag that was not
        /// written, or <see langword="null"/> to write them to the trace listeners.</param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        public IDisposable SubscribeMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken)
        {
            ValidateSubscribe(client, topic, logicalTags, payloadParser);
            var observer = new MitsubishiBulkWriteObserver(logicalTags, payloadParser, onError, cancellationToken);
            observer.Attach(client.SubscribeToNewMessages(topic).Subscribe(observer));
            return observer;
        }
    }

    /// <summary>Provides Mitsubishi logical-tag bulk bridges for asynchronous MQTT client sequences.</summary>
    /// <param name="client">The asynchronous MQTT client sequence.</param>
    extension(IObservableAsync<IMqttClient> client)
    {
        /// <summary>Publishes observed Mitsubishi logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The MQTT publish results.</returns>
        /// <remarks>A value the PLC did not deliver is written to the trace listeners and is not published.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> PublishMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            params string[] tagNames) =>
            ObservableSignalConversion.ToSignal(client.ToObservable().PublishMitsubishiTags(topic, logicalTags, tagNames));

        /// <summary>Publishes observed Mitsubishi logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="payloadFormatter">Formats each logical tag value. A value it rejects is written to the trace listeners
        /// and is not published.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> PublishMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            Func<LogicalTagValue, string> payloadFormatter,
            params string[] tagNames) =>
            ObservableSignalConversion.ToSignal(
                client.ToObservable().PublishMitsubishiTags(topic, logicalTags, payloadFormatter, tagNames));

        /// <summary>Writes MQTT payloads to multiple Mitsubishi logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="onError">Receives source and conversion failures and one failure for every logical tag that was not
        /// written, or <see langword="null"/> to write them to the trace listeners.</param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken) =>
            client.ToObservable().SubscribeMitsubishiTags(topic, logicalTags, payloadParser, onError, cancellationToken);
    }

    /// <summary>Provides Mitsubishi logical-tag bulk bridges for asynchronous resilient MQTT client sequences.</summary>
    /// <param name="client">The asynchronous resilient MQTT client sequence.</param>
    extension(IObservableAsync<IResilientMqttClient> client)
    {
        /// <summary>Publishes observed Mitsubishi logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        /// <remarks>A value the PLC did not deliver is written to the trace listeners and is not published.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            params string[] tagNames) =>
            ObservableSignalConversion.ToSignal(client.ToObservable().PublishMitsubishiTags(topic, logicalTags, tagNames));

        /// <summary>Publishes observed Mitsubishi logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="payloadFormatter">Formats each logical tag value. A value it rejects is written to the trace listeners
        /// and is not published.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            Func<LogicalTagValue, string> payloadFormatter,
            params string[] tagNames) =>
            ObservableSignalConversion.ToSignal(
                client.ToObservable().PublishMitsubishiTags(topic, logicalTags, payloadFormatter, tagNames));

        /// <summary>Writes MQTT payloads to multiple Mitsubishi logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Mitsubishi logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="onError">Receives source and conversion failures and one failure for every logical tag that was not
        /// written, or <see langword="null"/> to write them to the trace listeners.</param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeMitsubishiTags(
            string topic,
            MitsubishiLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken) =>
            client.ToObservable().SubscribeMitsubishiTags(topic, logicalTags, payloadParser, onError, cancellationToken);
    }

    /// <summary>Formats one logical tag value.</summary>
    /// <param name="value">The logical tag value.</param>
    /// <returns>The formatted value.</returns>
    extension(LogicalTagValue value)
    {
        /// <summary>Formats a logical-tag value for MQTT.</summary>
        /// <returns>The invariant payload.</returns>
        internal string FormatLogicalTagValue() => Convert.ToString(value.Value, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>Formats a value that was read from the PLC.</summary>
    /// <param name="value">The logical tag value.</param>
    /// <returns>The invariant payload.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the PLC did not deliver the value.</exception>
    private static string FormatReadValue(LogicalTagValue value) =>
        value.Quality == nameof(MitsubishiReactiveQuality.Error)
            ? throw new InvalidOperationException($"Logical tag '{value.TagName}' could not be read.")
            : value.FormatLogicalTagValue();

    /// <summary>Validates logical publish arguments.</summary>
    /// <typeparam name="TClient">The MQTT client type.</typeparam>
    /// <param name="client">The MQTT client sequence.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="logicalTags">The logical-tag client.</param>
    /// <param name="payloadFormatter">The payload formatter.</param>
    /// <param name="tagNames">The logical tag names.</param>
    private static void ValidatePublish<TClient>(
        IObservable<TClient> client,
        string topic,
        MitsubishiLogicalTagClient logicalTags,
        Func<LogicalTagValue, string> payloadFormatter,
        string[] tagNames)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(logicalTags);
        ArgumentNullException.ThrowIfNull(payloadFormatter);
        ValidateNames(tagNames);
    }

    /// <summary>Validates logical subscribe arguments.</summary>
    /// <typeparam name="TClient">The MQTT client type.</typeparam>
    /// <param name="client">The MQTT client sequence.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="logicalTags">The logical-tag client.</param>
    /// <param name="payloadParser">The payload parser.</param>
    private static void ValidateSubscribe<TClient>(
        IObservable<TClient> client,
        string topic,
        MitsubishiLogicalTagClient logicalTags,
        Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(logicalTags);
        ArgumentNullException.ThrowIfNull(payloadParser);
    }

    /// <summary>Validates a list of logical tag names.</summary>
    /// <param name="tagNames">The tag names to validate.</param>
    /// <exception cref="ArgumentException">Thrown when <c>tagNames.Length == 0</c>.</exception>
    private static void ValidateNames(string[] tagNames)
    {
        ArgumentNullException.ThrowIfNull(tagNames);
        if (tagNames.Length == 0)
        {
            throw new ArgumentException("At least one logical tag name is required.", nameof(tagNames));
        }
    }

    /// <summary>Serializes MQTT payloads into ordered Mitsubishi logical-tag writes.</summary>
    /// <param name="logicalTags">The logical-tag client.</param>
    /// <param name="payloadParser">The payload parser.</param>
    /// <param name="onError">The optional error callback.</param>
    /// <param name="cancellationToken">The write cancellation token.</param>
    internal sealed class MitsubishiBulkWriteObserver(
        MitsubishiLogicalTagClient logicalTags,
        Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
        Action<Exception>? onError,
        CancellationToken cancellationToken) : IObserver<MqttApplicationMessageReceivedEventArgs>, IDisposable
    {
        /// <summary>Synchronizes subscription lifetime and queued writes.</summary>
        private readonly Lock _gate = new();

        /// <summary>Cancels queued writes when the bridge is disposed.</summary>
        private readonly CancellationTokenSource _stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        /// <summary>Stores the current ordered write tail.</summary>
        private Task _pendingWrite = Task.CompletedTask;

        /// <summary>Stores the MQTT subscription.</summary>
        private IDisposable? _subscription;

        /// <summary>Stores whether this observer has been disposed.</summary>
        private bool _disposed;

        /// <summary>Gets the tail of the serialized write queue.</summary>
        internal Task PendingWrite => _pendingWrite;

        /// <inheritdoc/>
        public void Dispose()
        {
            IDisposable? subscription;
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                subscription = _subscription;
                _subscription = null;
            }

            subscription?.Dispose();
            _stopping.Cancel();
            _stopping.Dispose();
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnCompleted() => Dispose();

        /// <inheritdoc/>
        public void OnError(Exception error)
        {
            ArgumentNullException.ThrowIfNull(error);
            MitsubishiBridgeDiagnostics.Report(onError, MitsubishiBridgeDiagnostics.SourceFailure, error);
            Dispose();
        }

        /// <inheritdoc/>
        public void OnNext(MqttApplicationMessageReceivedEventArgs value)
        {
            ArgumentNullException.ThrowIfNull(value);
            var payload = value.ApplicationMessage.ConvertPayloadToString();
            var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Task previous;
            CancellationToken stopping;
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                previous = _pendingWrite;
                _pendingWrite = written.Task;
                stopping = _stopping.Token;
            }

            // The write runs outside the lock, because the parser, the driver and the error callback may dispose this observer on another thread.
            _ = WriteAfterAsync(previous, written, payload, stopping);
        }

        /// <summary>Attaches the MQTT subscription.</summary>
        /// <param name="subscription">The MQTT subscription.</param>
        internal void Attach(IDisposable subscription)
        {
            ArgumentNullException.ThrowIfNull(subscription);
            lock (_gate)
            {
                if (_disposed)
                {
                    subscription.Dispose();
                    return;
                }

                _subscription = subscription;
            }
        }

        /// <summary>Runs one write after the previous queued write completes.</summary>
        /// <param name="previous">The previous queued write.</param>
        /// <param name="written">Completes when this write has ended.</param>
        /// <param name="payload">The MQTT payload.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task representing the queued write.</returns>
        private async Task WriteAfterAsync(Task previous, TaskCompletionSource written, string payload, CancellationToken cancellationToken)
        {
            try
            {
                await previous.ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                var values = payloadParser(payload);
                ArgumentNullException.ThrowIfNull(values);
                var results = await logicalTags.WriteManyAsync(values, cancellationToken).ConfigureAwait(false);
                foreach (var result in results)
                {
                    if (!result.Succeeded)
                    {
                        MitsubishiBridgeDiagnostics.Report(
                            onError,
                            MitsubishiBridgeDiagnostics.WriteFailure,
                            new InvalidOperationException(result.Error));
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception error)
            {
                MitsubishiBridgeDiagnostics.Report(onError, MitsubishiBridgeDiagnostics.WriteFailure, error);
            }
            finally
            {
                written.SetResult();
            }
        }
    }
}
