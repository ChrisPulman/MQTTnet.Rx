// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.OmronPlc.Reactive;
#else
namespace MQTTnet.Rx.OmronPlc;
#endif

/// <summary>Provides MQTT bridges for Omron logical-tag bulk operations.</summary>
public static class OmronPlcBulkMqttExtensions
{
    /// <summary>Provides Omron logical-tag bulk bridges for MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Publishes observed Omron logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> PublishOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            params string[] tagNames) =>
            client.PublishOmronLogicalTags(topic, logicalTags, FormatLogicalTagValue, tagNames);

        /// <summary>Publishes observed Omron logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadFormatter">
        /// Formats each logical tag value. A value it rejects is written to the trace listeners and is not published.
        /// </param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<LogicalTagValue, string> payloadFormatter,
            params string[] tagNames)
        {
            ValidatePublish(client, topic, logicalTags, payloadFormatter, tagNames);
            return client.PublishMessage(ToMessages(logicalTags.ObserveMany(tagNames), topic, payloadFormatter));
        }

        /// <summary>Writes MQTT payloads to multiple Omron logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        public IDisposable SubscribeOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            CancellationToken cancellationToken)
        {
            ValidateSubscribe(client, topic, logicalTags, payloadParser);
            var observer = new OmronLogicalTagBulkWriteObserver(logicalTags, payloadParser, null, cancellationToken);
            observer.Attach(client.SubscribeToTopic(topic).Subscribe(observer));
            return observer;
        }

        /// <summary>Writes MQTT payloads to multiple Omron logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="onError">
        /// Receives payload conversion failures and one failure for every logical tag that was not written,
        /// or <see langword="null"/> to write them to the trace listeners.
        /// </param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        public IDisposable SubscribeOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken)
        {
            ValidateSubscribe(client, topic, logicalTags, payloadParser);
            var observer = new OmronLogicalTagBulkWriteObserver(logicalTags, payloadParser, onError, cancellationToken);
            observer.Attach(client.SubscribeToTopic(topic).Subscribe(observer));
            return observer;
        }
    }

    /// <summary>Provides Omron logical-tag bulk bridges for resilient MQTT client sequences.</summary>
    /// <param name="client">The resilient MQTT client sequence.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Publishes observed Omron logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            params string[] tagNames)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(logicalTags);
            ValidateNames(tagNames);
            return client.PublishMessage(ToMessages(logicalTags.ObserveMany(tagNames), topic, FormatLogicalTagValue));
        }

        /// <summary>Publishes observed Omron logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadFormatter">
        /// Formats each logical tag value. A value it rejects is written to the trace listeners and is not published.
        /// </param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<LogicalTagValue, string> payloadFormatter,
            params string[] tagNames)
        {
            ValidatePublish(client, topic, logicalTags, payloadFormatter, tagNames);
            return client.PublishMessage(ToMessages(logicalTags.ObserveMany(tagNames), topic, payloadFormatter));
        }

        /// <summary>Writes MQTT payloads to multiple Omron logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        public IDisposable SubscribeOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            CancellationToken cancellationToken)
        {
            ValidateSubscribe(client, topic, logicalTags, payloadParser);
            var observer = new OmronLogicalTagBulkWriteObserver(logicalTags, payloadParser, null, cancellationToken);
            observer.Attach(client.SubscribeToTopic(topic).Subscribe(observer));
            return observer;
        }

        /// <summary>Writes MQTT payloads to multiple Omron logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="onError">
        /// Receives payload conversion failures and one failure for every logical tag that was not written,
        /// or <see langword="null"/> to write them to the trace listeners.
        /// </param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        public IDisposable SubscribeOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken)
        {
            ValidateSubscribe(client, topic, logicalTags, payloadParser);
            var observer = new OmronLogicalTagBulkWriteObserver(logicalTags, payloadParser, onError, cancellationToken);
            observer.Attach(client.SubscribeToTopic(topic).Subscribe(observer));
            return observer;
        }
    }

    /// <summary>Provides Omron logical-tag bulk bridges for asynchronous MQTT client sequences.</summary>
    /// <param name="client">The asynchronous MQTT client sequence.</param>
    extension(IObservableAsync<IMqttClient> client)
    {
        /// <summary>Publishes observed Omron logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> PublishOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            params string[] tagNames) =>
            ObservableSignalConversion.ToSignal(client.ToObservable().PublishOmronLogicalTags(topic, logicalTags, tagNames));

        /// <summary>Publishes observed Omron logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadFormatter">
        /// Formats each logical tag value. A value it rejects is written to the trace listeners and is not published.
        /// </param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> PublishOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<LogicalTagValue, string> payloadFormatter,
            params string[] tagNames) =>
            ObservableSignalConversion.ToSignal(
                client.ToObservable().PublishOmronLogicalTags(topic, logicalTags, payloadFormatter, tagNames));

        /// <summary>Writes MQTT payloads to multiple Omron logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            CancellationToken cancellationToken) =>
            client.ToObservable().SubscribeOmronLogicalTags(topic, logicalTags, payloadParser, cancellationToken);

        /// <summary>Writes MQTT payloads to multiple Omron logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="onError">
        /// Receives payload conversion failures and one failure for every logical tag that was not written,
        /// or <see langword="null"/> to write them to the trace listeners.
        /// </param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken) =>
            client.ToObservable().SubscribeOmronLogicalTags(topic, logicalTags, payloadParser, onError, cancellationToken);
    }

    /// <summary>Provides Omron logical-tag bulk bridges for asynchronous resilient MQTT client sequences.</summary>
    /// <param name="client">The asynchronous resilient MQTT client sequence.</param>
    extension(IObservableAsync<IResilientMqttClient> client)
    {
        /// <summary>Publishes observed Omron logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            params string[] tagNames) =>
            ObservableSignalConversion.ToSignal(client.ToObservable().PublishOmronLogicalTags(topic, logicalTags, tagNames));

        /// <summary>Publishes observed Omron logical-tag values for many tags.</summary>
        /// <param name="topic">The MQTT topic that receives logical tag payloads.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadFormatter">
        /// Formats each logical tag value. A value it rejects is written to the trace listeners and is not published.
        /// </param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<LogicalTagValue, string> payloadFormatter,
            params string[] tagNames) =>
            ObservableSignalConversion.ToSignal(
                client.ToObservable().PublishOmronLogicalTags(topic, logicalTags, payloadFormatter, tagNames));

        /// <summary>Writes MQTT payloads to multiple Omron logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            CancellationToken cancellationToken) =>
            client.ToObservable().SubscribeOmronLogicalTags(topic, logicalTags, payloadParser, cancellationToken);

        /// <summary>Writes MQTT payloads to multiple Omron logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Omron logical-tag client.</param>
        /// <param name="payloadParser">Parses an MQTT payload into logical tag values.</param>
        /// <param name="onError">
        /// Receives payload conversion failures and one failure for every logical tag that was not written,
        /// or <see langword="null"/> to write them to the trace listeners.
        /// </param>
        /// <param name="cancellationToken">The cancellation token for queued writes.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeOmronLogicalTags(
            string topic,
            OmronLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError,
            CancellationToken cancellationToken) =>
            client.ToObservable().SubscribeOmronLogicalTags(topic, logicalTags, payloadParser, onError, cancellationToken);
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

    /// <summary>Pairs each formatted value with its topic and skips values that cannot be formatted.</summary>
    /// <param name="values">The observed logical tag values.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="payloadFormatter">The payload formatter.</param>
    /// <returns>The messages to publish.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(string Topic, string Payload)> ToMessages(
        IObservable<LogicalTagValue> values,
        string topic,
        Func<LogicalTagValue, string> payloadFormatter) =>
        values
            .Select(value =>
            {
                try
                {
                    return (Formatted: true, Payload: payloadFormatter(value));
                }
                catch (Exception error)
                {
                    OmronBridgeDiagnostics.Report(null, OmronBridgeDiagnostics.FormatFailure, error);
                    return (Formatted: false, Payload: string.Empty);
                }
            })
            .Where(static result => result.Formatted)
            .Select(result => (topic, result.Payload));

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
        OmronLogicalTagClient logicalTags,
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
        OmronLogicalTagClient logicalTags,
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

    /// <summary>Serializes MQTT payloads into ordered Omron logical-tag writes.</summary>
    /// <param name="logicalTags">The logical-tag client.</param>
    /// <param name="payloadParser">The payload parser.</param>
    /// <param name="onError">The optional error callback.</param>
    /// <param name="cancellationToken">The write cancellation token.</param>
    internal sealed class OmronLogicalTagBulkWriteObserver(
        OmronLogicalTagClient logicalTags,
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
            OmronBridgeDiagnostics.Report(onError, OmronBridgeDiagnostics.SourceFailure, error);
            Dispose();
        }

        /// <inheritdoc/>
        public void OnNext(MqttApplicationMessageReceivedEventArgs value)
        {
            ArgumentNullException.ThrowIfNull(value);
            var payload = value.ApplicationMessage.ConvertPayloadToString();
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _pendingWrite = WriteAfterAsync(_pendingWrite, payload, _stopping.Token);
            }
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
        /// <param name="payload">The MQTT payload.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task representing the queued write.</returns>
        private async Task WriteAfterAsync(Task previous, string payload, CancellationToken cancellationToken)
        {
            try
            {
                await previous.ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                var values = payloadParser(payload);
                ArgumentNullException.ThrowIfNull(values);
                ReportRejectedValues(
                    values,
                    await logicalTags.WriteManyAsync(values, cancellationToken).ConfigureAwait(false));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception error)
            {
                OmronBridgeDiagnostics.Report(onError, OmronBridgeDiagnostics.WriteFailure, error);
            }
        }

        /// <summary>Reports every value the logical-tag client did not write.</summary>
        /// <param name="values">The requested values.</param>
        /// <param name="results">The write results in the order of the requested values.</param>
        private void ReportRejectedValues(
            IReadOnlyCollection<LogicalTagValue> values,
            IReadOnlyList<TagOperationResult<LogicalTagValue>> results)
        {
            var index = 0;
            foreach (var value in values)
            {
                var result = results[index];
                index++;
                if (!result.Succeeded)
                {
                    OmronBridgeDiagnostics.Report(
                        onError,
                        OmronBridgeDiagnostics.WriteFailure,
                        new InvalidOperationException($"Logical tag '{value.TagName}' was not written: {result.Error}"));
                }
            }
        }
    }
}
