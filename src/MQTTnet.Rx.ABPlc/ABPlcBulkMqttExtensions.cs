// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.ABPlc.Reactive;
#else
namespace MQTTnet.Rx.ABPlc;
#endif

/// <summary>Provides MQTT bridges for Allen-Bradley bulk and logical-tag operations.</summary>
public static class ABPlcBulkMqttExtensions
{
    /// <summary>Formats the values of one bulk read as a JSON object.</summary>
    private static readonly Func<IReadOnlyDictionary<string, object?>, string> BulkValueFormatter = PlcValueJson.Serialize;

    /// <summary>Formats one logical-tag value.</summary>
    private static readonly Func<LogicalTagValue, string> LogicalValueFormatter = ABPlcBulkPayloadFormatter.FormatLogicalTagValue;

    /// <summary>Provides bulk Allen-Bradley bridges for standard MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Publishes observed Allen-Bradley values for multiple variables as one MQTT payload.</summary>
        /// <param name="topic">The MQTT topic that receives the bulk payload.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="variables">The PLC variables to observe in one bulk read.</param>
        /// <returns>The MQTT publish results.</returns>
        /// <remarks>
        /// The payload is one JSON object in which NaN and infinite numbers are named literals. Trimmed and Native AOT
        /// applications need the overload with a payload formatter for values of application-defined types.
        /// </remarks>
        public IObservable<MqttClientPublishResult> PublishABPlcTags(
            string topic,
            IABPlcRx plc,
            params string[] variables)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(plc);
            ValidateVariables(variables);
            return client.PublishMessage(BridgeMessages.Create(plc.ObserveMany(variables), topic, BulkValueFormatter));
        }

        /// <summary>Publishes observed Allen-Bradley values for multiple variables as one MQTT payload.</summary>
        /// <param name="topic">The MQTT topic that receives the bulk payload.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadFormatter">Formats the observed variable/value map.</param>
        /// <param name="variables">The PLC variables to observe in one bulk read.</param>
        /// <returns>The MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter,
            params string[] variables)
        {
            ValidateBulk(client, topic, plc, payloadFormatter, variables);
            return client.PublishMessage(BridgeMessages.Create(plc.ObserveMany(variables), topic, payloadFormatter));
        }

        /// <summary>Writes a bulk MQTT payload to multiple Allen-Bradley PLC variables.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadParser">Converts an MQTT payload into variable values.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<string, IReadOnlyDictionary<string, object?>> payloadParser) =>
            client.SubscribeABPlcTags(topic, plc, payloadParser, null);

        /// <summary>Writes a bulk MQTT payload to multiple Allen-Bradley PLC variables.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadParser">Converts an MQTT payload into variable values.</param>
        /// <param name="onError">Receives payload conversion failures and one failure for each variable that is not written, or <see langword="null"/> to trace them.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        public IDisposable SubscribeABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<string, IReadOnlyDictionary<string, object?>> payloadParser,
            Action<Exception>? onError)
        {
            ValidateSubscribe(client, topic, plc, payloadParser);
            var observer = new ABPlcBulkWriteObserver(plc, payloadParser, onError);
            observer.Attach(client.SubscribeToNewMessages(topic).Subscribe(observer));
            return observer;
        }

        /// <summary>Publishes observed logical-tag values through the Allen-Bradley logical tag client.</summary>
        /// <param name="topic">The MQTT topic that receives logical-tag values.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="tagName">The registered logical tag name.</param>
        /// <returns>The MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishABLogicalTag(
            string topic,
            ABLogicalTagClient logicalTags,
            string tagName)
        {
            var publishResults = client.PublishABLogicalTag(topic, logicalTags, tagName, LogicalValueFormatter);
            return publishResults;
        }

        /// <summary>Publishes observed logical-tag values through the Allen-Bradley logical tag client.</summary>
        /// <param name="topic">The MQTT topic that receives logical-tag values.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="tagName">The registered logical tag name.</param>
        /// <param name="payloadFormatter">Formats each logical-tag value as an MQTT payload.</param>
        /// <returns>The MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishABLogicalTag(
            string topic,
            ABLogicalTagClient logicalTags,
            string tagName,
            Func<LogicalTagValue, string> payloadFormatter)
        {
            ValidateLogical(client, topic, logicalTags, tagName, payloadFormatter);
            return client.PublishMessage(BridgeMessages.Create(logicalTags.Observe(tagName), topic, payloadFormatter));
        }

        /// <summary>Writes MQTT payloads to registered Allen-Bradley logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="payloadParser">Converts MQTT payloads into logical-tag values.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABLogicalTags(
            string topic,
            ABLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser) =>
            client.SubscribeABLogicalTags(topic, logicalTags, payloadParser, null);

        /// <summary>Writes MQTT payloads to registered Allen-Bradley logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="payloadParser">Converts MQTT payloads into logical-tag values.</param>
        /// <param name="onError">Receives payload conversion failures and one failure for each logical tag that is not written, or <see langword="null"/> to trace them.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        public IDisposable SubscribeABLogicalTags(
            string topic,
            ABLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError)
        {
            ValidateLogicalSubscribe(client, topic, logicalTags, payloadParser);
            var observer = new ABLogicalTagBulkWriteObserver(logicalTags, payloadParser, onError);
            observer.Attach(client.SubscribeToNewMessages(topic).Subscribe(observer));
            return observer;
        }
    }

    /// <summary>Provides bulk Allen-Bradley bridges for resilient MQTT client sequences.</summary>
    /// <param name="client">The resilient MQTT client sequence.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Publishes observed Allen-Bradley values for multiple variables as one MQTT payload.</summary>
        /// <param name="topic">The MQTT topic that receives the bulk payload.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="variables">The PLC variables to observe in one bulk read.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        /// <remarks>
        /// The payload is one JSON object in which NaN and infinite numbers are named literals. Trimmed and Native AOT
        /// applications need the overload with a payload formatter for values of application-defined types.
        /// </remarks>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishABPlcTags(
            string topic,
            IABPlcRx plc,
            params string[] variables)
        {
            var publishResults = client.PublishABPlcTags(topic, plc, BulkValueFormatter, variables);
            return publishResults;
        }

        /// <summary>Publishes observed Allen-Bradley values for multiple variables as one MQTT payload.</summary>
        /// <param name="topic">The MQTT topic that receives the bulk payload.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadFormatter">Formats the observed variable/value map.</param>
        /// <param name="variables">The PLC variables to observe in one bulk read.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter,
            params string[] variables)
        {
            ValidateBulk(client, topic, plc, payloadFormatter, variables);
            return client.PublishMessage(BridgeMessages.Create(plc.ObserveMany(variables), topic, payloadFormatter));
        }

        /// <summary>Writes a bulk MQTT payload to multiple Allen-Bradley PLC variables.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadParser">Converts an MQTT payload into variable values.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<string, IReadOnlyDictionary<string, object?>> payloadParser) =>
            client.SubscribeABPlcTags(topic, plc, payloadParser, null);

        /// <summary>Writes a bulk MQTT payload to multiple Allen-Bradley PLC variables.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadParser">Converts an MQTT payload into variable values.</param>
        /// <param name="onError">Receives payload conversion failures and one failure for each variable that is not written, or <see langword="null"/> to trace them.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        public IDisposable SubscribeABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<string, IReadOnlyDictionary<string, object?>> payloadParser,
            Action<Exception>? onError)
        {
            ValidateSubscribe(client, topic, plc, payloadParser);
            var observer = new ABPlcBulkWriteObserver(plc, payloadParser, onError);
            observer.Attach(client.SubscribeToNewMessages(topic).Subscribe(observer));
            return observer;
        }

        /// <summary>Publishes observed logical-tag values through the Allen-Bradley logical tag client.</summary>
        /// <param name="topic">The MQTT topic that receives logical-tag values.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="tagName">The registered logical tag name.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishABLogicalTag(
            string topic,
            ABLogicalTagClient logicalTags,
            string tagName)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(logicalTags);
            ArgumentException.ThrowIfNullOrWhiteSpace(tagName);
            return client.PublishMessage(BridgeMessages.Create(logicalTags.Observe(tagName), topic, LogicalValueFormatter));
        }

        /// <summary>Publishes observed logical-tag values through the Allen-Bradley logical tag client.</summary>
        /// <param name="topic">The MQTT topic that receives logical-tag values.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="tagName">The registered logical tag name.</param>
        /// <param name="payloadFormatter">Formats each logical-tag value as an MQTT payload.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishABLogicalTag(
            string topic,
            ABLogicalTagClient logicalTags,
            string tagName,
            Func<LogicalTagValue, string> payloadFormatter)
        {
            ValidateLogical(client, topic, logicalTags, tagName, payloadFormatter);
            return client.PublishMessage(BridgeMessages.Create(logicalTags.Observe(tagName), topic, payloadFormatter));
        }

        /// <summary>Writes MQTT payloads to registered Allen-Bradley logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="payloadParser">Converts MQTT payloads into logical-tag values.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABLogicalTags(
            string topic,
            ABLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser) =>
            client.SubscribeABLogicalTags(topic, logicalTags, payloadParser, null);

        /// <summary>Writes MQTT payloads to registered Allen-Bradley logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="payloadParser">Converts MQTT payloads into logical-tag values.</param>
        /// <param name="onError">Receives payload conversion failures and one failure for each logical tag that is not written, or <see langword="null"/> to trace them.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        public IDisposable SubscribeABLogicalTags(
            string topic,
            ABLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError)
        {
            ValidateLogicalSubscribe(client, topic, logicalTags, payloadParser);
            var observer = new ABLogicalTagBulkWriteObserver(logicalTags, payloadParser, onError);
            observer.Attach(client.SubscribeToNewMessages(topic).Subscribe(observer));
            return observer;
        }
    }

    /// <summary>Provides bulk Allen-Bradley bridges for asynchronous MQTT client sequences.</summary>
    /// <param name="client">The asynchronous MQTT client sequence.</param>
    extension(IObservableAsync<IMqttClient> client)
    {
        /// <summary>Publishes observed Allen-Bradley values for multiple variables as one MQTT payload.</summary>
        /// <param name="topic">The MQTT topic that receives the bulk payload.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="variables">The PLC variables to observe in one bulk read.</param>
        /// <returns>The MQTT publish results.</returns>
        /// <remarks>
        /// The payload is one JSON object in which NaN and infinite numbers are named literals. Trimmed and Native AOT
        /// applications need the overload with a payload formatter for values of application-defined types.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> PublishABPlcTags(
            string topic,
            IABPlcRx plc,
            params string[] variables) =>
            ObservableSignalConversion.ToSignal(client.ToObservable().PublishABPlcTags(topic, plc, variables));

        /// <summary>Publishes observed Allen-Bradley values for multiple variables as one MQTT payload.</summary>
        /// <param name="topic">The MQTT topic that receives the bulk payload.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadFormatter">Formats the observed variable/value map.</param>
        /// <param name="variables">The PLC variables to observe in one bulk read.</param>
        /// <returns>The MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> PublishABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter,
            params string[] variables) =>
            ObservableSignalConversion.ToSignal(
                client.ToObservable().PublishABPlcTags(topic, plc, payloadFormatter, variables));

        /// <summary>Writes a bulk MQTT payload to multiple Allen-Bradley PLC variables.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadParser">Converts an MQTT payload into variable values.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<string, IReadOnlyDictionary<string, object?>> payloadParser) =>
            client.ToObservable().SubscribeABPlcTags(topic, plc, payloadParser);

        /// <summary>Writes a bulk MQTT payload to multiple Allen-Bradley PLC variables.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadParser">Converts an MQTT payload into variable values.</param>
        /// <param name="onError">Receives payload conversion failures and one failure for each variable that is not written, or <see langword="null"/> to trace them.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<string, IReadOnlyDictionary<string, object?>> payloadParser,
            Action<Exception>? onError) =>
            client.ToObservable().SubscribeABPlcTags(topic, plc, payloadParser, onError);

        /// <summary>Publishes observed logical-tag values through the Allen-Bradley logical tag client.</summary>
        /// <param name="topic">The MQTT topic that receives logical-tag values.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="tagName">The registered logical tag name.</param>
        /// <returns>The MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> PublishABLogicalTag(
            string topic,
            ABLogicalTagClient logicalTags,
            string tagName) =>
            ObservableSignalConversion.ToSignal(client.ToObservable().PublishABLogicalTag(topic, logicalTags, tagName));

        /// <summary>Publishes observed logical-tag values through the Allen-Bradley logical tag client.</summary>
        /// <param name="topic">The MQTT topic that receives logical-tag values.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="tagName">The registered logical tag name.</param>
        /// <param name="payloadFormatter">Formats each logical-tag value as an MQTT payload.</param>
        /// <returns>The MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttClientPublishResult> PublishABLogicalTag(
            string topic,
            ABLogicalTagClient logicalTags,
            string tagName,
            Func<LogicalTagValue, string> payloadFormatter) =>
            ObservableSignalConversion.ToSignal(
                client.ToObservable().PublishABLogicalTag(topic, logicalTags, tagName, payloadFormatter));

        /// <summary>Writes MQTT payloads to registered Allen-Bradley logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="payloadParser">Converts MQTT payloads into logical-tag values.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABLogicalTags(
            string topic,
            ABLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser) =>
            client.ToObservable().SubscribeABLogicalTags(topic, logicalTags, payloadParser);

        /// <summary>Writes MQTT payloads to registered Allen-Bradley logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="payloadParser">Converts MQTT payloads into logical-tag values.</param>
        /// <param name="onError">Receives payload conversion failures and one failure for each logical tag that is not written, or <see langword="null"/> to trace them.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABLogicalTags(
            string topic,
            ABLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError) =>
            client.ToObservable().SubscribeABLogicalTags(topic, logicalTags, payloadParser, onError);
    }

    /// <summary>Provides bulk Allen-Bradley bridges for asynchronous resilient MQTT client sequences.</summary>
    /// <param name="client">The asynchronous resilient MQTT client sequence.</param>
    extension(IObservableAsync<IResilientMqttClient> client)
    {
        /// <summary>Publishes observed Allen-Bradley values for multiple variables as one MQTT payload.</summary>
        /// <param name="topic">The MQTT topic that receives the bulk payload.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="variables">The PLC variables to observe in one bulk read.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        /// <remarks>
        /// The payload is one JSON object in which NaN and infinite numbers are named literals. Trimmed and Native AOT
        /// applications need the overload with a payload formatter for values of application-defined types.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABPlcTags(
            string topic,
            IABPlcRx plc,
            params string[] variables) =>
            ObservableSignalConversion.ToSignal(client.ToObservable().PublishABPlcTags(topic, plc, variables));

        /// <summary>Publishes observed Allen-Bradley values for multiple variables as one MQTT payload.</summary>
        /// <param name="topic">The MQTT topic that receives the bulk payload.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadFormatter">Formats the observed variable/value map.</param>
        /// <param name="variables">The PLC variables to observe in one bulk read.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter,
            params string[] variables) =>
            ObservableSignalConversion.ToSignal(
                client.ToObservable().PublishABPlcTags(topic, plc, payloadFormatter, variables));

        /// <summary>Writes a bulk MQTT payload to multiple Allen-Bradley PLC variables.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadParser">Converts an MQTT payload into variable values.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<string, IReadOnlyDictionary<string, object?>> payloadParser) =>
            client.ToObservable().SubscribeABPlcTags(topic, plc, payloadParser);

        /// <summary>Writes a bulk MQTT payload to multiple Allen-Bradley PLC variables.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plc">The configured PLC connection.</param>
        /// <param name="payloadParser">Converts an MQTT payload into variable values.</param>
        /// <param name="onError">Receives payload conversion failures and one failure for each variable that is not written, or <see langword="null"/> to trace them.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABPlcTags(
            string topic,
            IABPlcRx plc,
            Func<string, IReadOnlyDictionary<string, object?>> payloadParser,
            Action<Exception>? onError) =>
            client.ToObservable().SubscribeABPlcTags(topic, plc, payloadParser, onError);

        /// <summary>Publishes observed logical-tag values through the Allen-Bradley logical tag client.</summary>
        /// <param name="topic">The MQTT topic that receives logical-tag values.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="tagName">The registered logical tag name.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABLogicalTag(
            string topic,
            ABLogicalTagClient logicalTags,
            string tagName) =>
            ObservableSignalConversion.ToSignal(client.ToObservable().PublishABLogicalTag(topic, logicalTags, tagName));

        /// <summary>Publishes observed logical-tag values through the Allen-Bradley logical tag client.</summary>
        /// <param name="topic">The MQTT topic that receives logical-tag values.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="tagName">The registered logical tag name.</param>
        /// <param name="payloadFormatter">Formats each logical-tag value as an MQTT payload.</param>
        /// <returns>The resilient MQTT publish results.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABLogicalTag(
            string topic,
            ABLogicalTagClient logicalTags,
            string tagName,
            Func<LogicalTagValue, string> payloadFormatter) =>
            ObservableSignalConversion.ToSignal(
                client.ToObservable().PublishABLogicalTag(topic, logicalTags, tagName, payloadFormatter));

        /// <summary>Writes MQTT payloads to registered Allen-Bradley logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="payloadParser">Converts MQTT payloads into logical-tag values.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABLogicalTags(
            string topic,
            ABLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser) =>
            client.ToObservable().SubscribeABLogicalTags(topic, logicalTags, payloadParser);

        /// <summary>Writes MQTT payloads to registered Allen-Bradley logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="logicalTags">The Allen-Bradley logical-tag client.</param>
        /// <param name="payloadParser">Converts MQTT payloads into logical-tag values.</param>
        /// <param name="onError">Receives payload conversion failures and one failure for each logical tag that is not written, or <see langword="null"/> to trace them.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeABLogicalTags(
            string topic,
            ABLogicalTagClient logicalTags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
            Action<Exception>? onError) =>
            client.ToObservable().SubscribeABLogicalTags(topic, logicalTags, payloadParser, onError);
    }

    /// <summary>Validates bulk publish arguments.</summary>
    /// <typeparam name="TClient">The MQTT client type.</typeparam>
    /// <param name="client">The MQTT client sequence.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="plc">The PLC connection.</param>
    /// <param name="payloadFormatter">The payload formatter.</param>
    /// <param name="variables">The PLC variables.</param>
    private static void ValidateBulk<TClient>(
        IObservable<TClient> client,
        string topic,
        IABPlcRx plc,
        Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter,
        string[] variables)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(plc);
        ArgumentNullException.ThrowIfNull(payloadFormatter);
        ValidateVariables(variables);
    }

    /// <summary>Validates that at least one PLC variable has been supplied.</summary>
    /// <param name="variables">The PLC variables to publish.</param>
    /// <exception cref="ArgumentException">Thrown when <c>variables.Length == 0</c>.</exception>
    private static void ValidateVariables(string[] variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (variables.Length == 0)
        {
            throw new ArgumentException("At least one PLC variable is required.", nameof(variables));
        }
    }

    /// <summary>Validates bulk subscribe arguments.</summary>
    /// <typeparam name="TClient">The MQTT client type.</typeparam>
    /// <param name="client">The MQTT client sequence.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="plc">The PLC connection.</param>
    /// <param name="payloadParser">The payload parser.</param>
    private static void ValidateSubscribe<TClient>(
        IObservable<TClient> client,
        string topic,
        IABPlcRx plc,
        Func<string, IReadOnlyDictionary<string, object?>> payloadParser)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(plc);
        ArgumentNullException.ThrowIfNull(payloadParser);
    }

    /// <summary>Validates logical publish arguments.</summary>
    /// <typeparam name="TClient">The MQTT client type.</typeparam>
    /// <param name="client">The MQTT client sequence.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="logicalTags">The logical-tag client.</param>
    /// <param name="tagName">The logical tag name.</param>
    /// <param name="payloadFormatter">The payload formatter.</param>
    private static void ValidateLogical<TClient>(
        IObservable<TClient> client,
        string topic,
        ABLogicalTagClient logicalTags,
        string tagName,
        Func<LogicalTagValue, string> payloadFormatter)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(logicalTags);
        ArgumentException.ThrowIfNullOrWhiteSpace(tagName);
        ArgumentNullException.ThrowIfNull(payloadFormatter);
    }

    /// <summary>Validates logical subscribe arguments.</summary>
    /// <typeparam name="TClient">The MQTT client type.</typeparam>
    /// <param name="client">The MQTT client sequence.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <param name="logicalTags">The logical-tag client.</param>
    /// <param name="payloadParser">The payload parser.</param>
    private static void ValidateLogicalSubscribe<TClient>(
        IObservable<TClient> client,
        string topic,
        ABLogicalTagClient logicalTags,
        Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(logicalTags);
        ArgumentNullException.ThrowIfNull(payloadParser);
    }

    /// <summary>Serializes MQTT payloads into ordered Allen-Bradley bulk writes.</summary>
    /// <param name="plc">The PLC connection.</param>
    /// <param name="payloadParser">The payload parser.</param>
    /// <param name="onError">The optional error callback.</param>
    internal sealed class ABPlcBulkWriteObserver(
        IABPlcRx plc,
        Func<string, IReadOnlyDictionary<string, object?>> payloadParser,
        Action<Exception>? onError) :
        OrderedWriteObserver<IReadOnlyDictionary<string, object?>>(onError)
    {
        /// <inheritdoc/>
        protected override IReadOnlyDictionary<string, object?> Parse(string payload)
        {
            var values = payloadParser(payload);
            ArgumentNullException.ThrowIfNull(values);
            return values;
        }

        /// <inheritdoc/>
        protected override async Task WriteAsync(
            IReadOnlyDictionary<string, object?> value,
            CancellationToken cancellationToken)
        {
            var results = await plc.WriteManyAsync(value, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var missing = new HashSet<string>(value.Keys, StringComparer.Ordinal);
            foreach (var result in results)
            {
                var variable = result.Tag.Variable;
                _ = missing.Remove(variable);
                if (result.StatusCode == PlcTagStatus.StatusOK)
                {
                    continue;
                }

                var status = PlcTagStatus.DecodeError(result.StatusCode);
                Errors.Report(new InvalidOperationException(
                    $"The PLC rejected the write to variable '{variable}' with status {result.StatusCode} ({status})."));
            }

            foreach (var variable in missing)
            {
                Errors.Report(new InvalidOperationException($"The PLC connection has no variable '{variable}'."));
            }
        }
    }

    /// <summary>Serializes MQTT payloads into ordered Allen-Bradley logical-tag writes.</summary>
    /// <param name="logicalTags">The logical-tag client.</param>
    /// <param name="payloadParser">The payload parser.</param>
    /// <param name="onError">The optional error callback.</param>
    internal sealed class ABLogicalTagBulkWriteObserver(
        ABLogicalTagClient logicalTags,
        Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser,
        Action<Exception>? onError) :
        OrderedWriteObserver<IReadOnlyCollection<LogicalTagValue>>(onError)
    {
        /// <inheritdoc/>
        protected override IReadOnlyCollection<LogicalTagValue> Parse(string payload)
        {
            var values = payloadParser(payload);
            ArgumentNullException.ThrowIfNull(values);
            return values;
        }

        /// <inheritdoc/>
        protected override async Task WriteAsync(
            IReadOnlyCollection<LogicalTagValue> value,
            CancellationToken cancellationToken)
        {
            var results = await logicalTags.WriteManyAsync(value, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            Errors.ReportFailedWrites(value, results);
        }
    }

    /// <summary>Serializes MQTT writes without blocking the MQTT callback thread.</summary>
    /// <typeparam name="T">The parsed write value type.</typeparam>
    /// <param name="onError">The optional error callback.</param>
#if NET11_0_OR_GREATER
    internal closed class OrderedWriteObserver<T>(Action<Exception>? onError) : IObserver<MqttApplicationMessageReceivedEventArgs>, IDisposable
#else
    internal abstract class OrderedWriteObserver<T>(Action<Exception>? onError) : IObserver<MqttApplicationMessageReceivedEventArgs>, IDisposable
#endif
    {
        /// <summary>Synchronizes subscription lifetime and queued writes.</summary>
        private readonly Lock _gate = new();

        /// <summary>Cancels queued writes when the bridge is disposed.</summary>
        private readonly CancellationTokenSource _stopping = new();

        /// <summary>Stores the current ordered write tail.</summary>
        private Task _pendingWrite = Task.CompletedTask;

        /// <summary>Stores the MQTT subscription.</summary>
        private IDisposable? _subscription;

        /// <summary>Stores whether this observer has been disposed.</summary>
        private bool _disposed;

        /// <summary>Gets the reporter that receives write failures.</summary>
        internal BridgeErrorReporter Errors { get; } = new(onError);

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => Dispose(true);

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnCompleted() => Dispose();

        /// <inheritdoc/>
        public void OnError(Exception error)
        {
            ArgumentNullException.ThrowIfNull(error);
            try
            {
                Errors.Report(error);
            }
            finally
            {
                Dispose();
            }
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

        /// <summary>Attaches the MQTT subscription owned by this observer.</summary>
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

        /// <summary>Parses one MQTT payload.</summary>
        /// <param name="payload">The MQTT payload.</param>
        /// <returns>The parsed write value.</returns>
        protected abstract T Parse(string payload);

        /// <summary>Writes one parsed value to the underlying driver.</summary>
        /// <param name="value">The parsed write value.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task representing the write operation.</returns>
        protected abstract Task WriteAsync(T value, CancellationToken cancellationToken);

        /// <summary>Releases the observer resources.</summary>
        /// <param name="disposing">Whether managed resources should be released.</param>
        protected virtual void Dispose(bool disposing)
        {
            _ = disposing;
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
                await WriteAsync(Parse(payload), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception error)
            {
                Errors.Report(error);
            }
            finally
            {
                written.SetResult();
            }
        }
    }
}
