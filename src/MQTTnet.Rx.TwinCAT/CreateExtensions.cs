// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Provides MQTT helpers for publishing and subscribing to TwinCAT PLC variables.</summary>
/// <remarks>
/// All helpers bridge an MQTT client stream and an already configured TwinCAT connection or hash table.
/// </remarks>
public static partial class CreateExtensions
{
    /// <summary>The error raised when TwinCAT emits a null value.</summary>
    private const string NullObservedValueMessage = "The observed TwinCAT value cannot be null.";

    /// <summary>The default quality assigned to logical tag values written from MQTT payloads.</summary>
    private const string DefaultLogicalTagQuality = "Good";

    /// <summary>Provides MQTT helpers for standard MQTT clients.</summary>
    /// <param name="client">The observable sequence of MQTT clients.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Reads a TwinCAT PLC variable and publishes the read response to an MQTT topic when subscribed.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(ReadOnce<object>(plc, plcVariable, null), topic));
        }

        /// <summary>Reads a TwinCAT PLC variable by correlation ID and publishes the read response to an MQTT topic.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="id">The operation correlation identifier.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            string id,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(ReadOnce<object>(plc, plcVariable, id), topic));
        }

        /// <summary>Reads a TwinCAT PLC array or string variable and publishes the read response to an MQTT topic when subscribed.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="arrayLength">The array or string length to request from ADS.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            int arrayLength,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(ReadOnce<object>(plc, plcVariable, arrayLength, null), topic));
        }

        /// <summary>Reads a TwinCAT PLC array or string variable by correlation ID and publishes the read response.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="arrayLength">The array or string length to request from ADS.</param>
        /// <param name="id">The operation correlation identifier.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            int arrayLength,
            string id,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(ReadOnce<object>(plc, plcVariable, arrayLength, id), topic));
        }

        /// <summary>Publishes a TwinCAT PLC variable to an MQTT topic.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to observe.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcPlcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(
                CreateMessages<T>(TwinCatRxExtensions.Observe(plc, plcVariable, static value => value), topic));
        }

        /// <summary>Publishes a TwinCAT hash-table value to an MQTT topic.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to observe.</param>
        /// <param name="plc">The configured PLC hash table.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcPlcTag<T>(
            string topic,
            string plcVariable,
            IHashTableRx plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(plc.Observe(plcVariable, static value => value), topic));
        }

        /// <summary>Publishes a TwinCAT structure table member to an MQTT topic.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="memberName">The structure table member name to observe.</param>
        /// <param name="structure">The configured TwinCAT structure table.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcStructMember<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(memberName);
            ArgumentNullException.ThrowIfNull(structure);

            return client.PublishMessage(CreateMessages<T>(structure.Observe(memberName, static value => value), topic));
        }

        /// <summary>Subscribes to an MQTT topic and writes received values to a TwinCAT PLC variable.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plcVariable">The PLC variable to update.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a PLC variable value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcTag(topic, plcVariable, plc, payloadFactory, null);

        /// <summary>Subscribes to an MQTT topic and writes received values to a TwinCAT PLC variable with a correlation identifier.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plcVariable">The PLC variable to update.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="id">The write correlation identifier.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a PLC variable value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            string id,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcTag(topic, plcVariable, plc, id, payloadFactory, null);

        /// <summary>Subscribes to an MQTT topic and writes received values to a TwinCAT hash-table member.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="memberName">The hash-table member to update.</param>
        /// <param name="structure">The configured hash table or TwinCAT structure table.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a member value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-hash subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcStructMember<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcStructMember(topic, memberName, structure, payloadFactory, null);

        /// <summary>Subscribes to an MQTT topic and writes received values through TwinCAT structure clone/write semantics.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="memberName">The structure member to update.</param>
        /// <param name="structure">The configured TwinCAT structure table.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a member value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-structure subscription.</returns>
        [RequiresUnreferencedCode(StructureWriteReflection)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcStructWrite<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcStructWrite(topic, memberName, structure, payloadFactory, null);

        /// <summary>Publishes observed TwinCAT logical-tag values to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFormatter">Converts a logical tag value into MQTT payload text.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcLogicalTags(
            string topic,
            IReadOnlyCollection<string> tagNames,
            TwinCatLogicalTagClient tags,
            Func<LogicalTagValue, string> payloadFormatter)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tagNames);
            ArgumentNullException.ThrowIfNull(tags);
            ArgumentNullException.ThrowIfNull(payloadFormatter);

            return client.PublishMessage(TwinCatBridgeMessages.Create(tags.ObserveMany(tagNames), topic, payloadFormatter));
        }

        /// <summary>Reads TwinCAT logical tags and publishes each read result to an MQTT topic when subscribed.</summary>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="tagNames">The logical tag names to read.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFormatter">Converts a logical tag operation result into MQTT payload text.</param>
        /// <returns>A sequence of MQTT publish results.</returns>
        public IObservable<MqttClientPublishResult> PublishTcLogicalTagReads(
            string topic,
            IReadOnlyCollection<string> tagNames,
            TwinCatLogicalTagClient tags,
            Func<TagOperationResult<LogicalTagValue>, string> payloadFormatter)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tagNames);
            ArgumentNullException.ThrowIfNull(tags);
            ArgumentNullException.ThrowIfNull(payloadFormatter);

            return client.PublishMessage(
                TwinCatBridgeMessages.Create(
                    Signal.FromAsync(cancellationToken => ReadLogicalTagsAsync(tags, tagNames, cancellationToken))
                        .SelectMany(CreateLogicalTagResultEnumerator()),
                    topic,
                    payloadFormatter));
        }

        /// <summary>Subscribes to an MQTT topic and writes parsed values to a TwinCAT logical tag.</summary>
        /// <typeparam name="T">The logical tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tagName">The logical tag to update.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a logical tag value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcLogicalTag<T>(
            string topic,
            string tagName,
            TwinCatLogicalTagClient tags,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcLogicalTag(topic, tagName, tags, payloadFactory, null);

        /// <summary>Subscribes to an MQTT topic and writes parsed values to one or more TwinCAT logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into logical tag values. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcLogicalTags(
            string topic,
            TwinCatLogicalTagClient tags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory) =>
            client.SubscribeTcLogicalTags(topic, tags, payloadFactory, null);
    }

    /// <summary>Provides MQTT helpers for resilient MQTT clients.</summary>
    /// <param name="client">The observable sequence of resilient MQTT clients.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Reads a TwinCAT PLC variable and publishes the read response through a resilient MQTT client.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(ReadOnce<object>(plc, plcVariable, null), topic));
        }

        /// <summary>Reads a correlated TwinCAT PLC variable and publishes the read response through a resilient MQTT client.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="id">The operation correlation identifier.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            string id,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(ReadOnce<object>(plc, plcVariable, id), topic));
        }

        /// <summary>Reads a TwinCAT PLC array or string variable and publishes the read response through a resilient MQTT client.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="arrayLength">The array or string length to request from ADS.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            int arrayLength,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(ReadOnce<object>(plc, plcVariable, arrayLength, null), topic));
        }

        /// <summary>Reads a correlated TwinCAT PLC array or string variable through a resilient MQTT client.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="arrayLength">The array or string length to request from ADS.</param>
        /// <param name="id">The operation correlation identifier.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            int arrayLength,
            string id,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(ReadOnce<object>(plc, plcVariable, arrayLength, id), topic));
        }

        /// <summary>Publishes a TwinCAT PLC variable through a resilient MQTT client.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to observe.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(
                CreateMessages<T>(TwinCatRxExtensions.Observe(plc, plcVariable, static value => value), topic));
        }

        /// <summary>Publishes a TwinCAT hash-table value through a resilient MQTT client.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to observe.</param>
        /// <param name="plc">The configured PLC hash table.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(
            string topic,
            string plcVariable,
            IHashTableRx plc,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);

            return client.PublishMessage(CreateMessages<T>(plc.Observe(plcVariable, static value => value), topic));
        }

        /// <summary>Publishes a TwinCAT structure table member through a resilient MQTT client.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="memberName">The structure table member name to observe.</param>
        /// <param name="structure">The configured TwinCAT structure table.</param>
        /// <param name="typeWitness">Optional values used only to infer <typeparamref name="T"/>.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcStructMember<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            params T[] typeWitness)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(memberName);
            ArgumentNullException.ThrowIfNull(structure);

            return client.PublishMessage(CreateMessages<T>(structure.Observe(memberName, static value => value), topic));
        }

        /// <summary>Subscribes to an MQTT topic and writes received values through a TwinCAT connection.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plcVariable">The PLC variable to update.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a PLC variable value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcTag(topic, plcVariable, plc, payloadFactory, null);

        /// <summary>Subscribes to an MQTT topic and writes received values through a TwinCAT connection with a correlation ID.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plcVariable">The PLC variable to update.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="id">The write correlation identifier.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a PLC variable value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            string id,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcTag(topic, plcVariable, plc, id, payloadFactory, null);

        /// <summary>Subscribes to an MQTT topic and writes received values to a TwinCAT hash-table member.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="memberName">The hash-table member to update.</param>
        /// <param name="structure">The configured hash table or TwinCAT structure table.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a member value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-hash subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcStructMember<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcStructMember(topic, memberName, structure, payloadFactory, null);

        /// <summary>Subscribes to an MQTT topic and writes received values through TwinCAT structure clone/write semantics.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="memberName">The structure member to update.</param>
        /// <param name="structure">The configured TwinCAT structure table.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a member value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-structure subscription.</returns>
        [RequiresUnreferencedCode(StructureWriteReflection)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcStructWrite<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcStructWrite(topic, memberName, structure, payloadFactory, null);

        /// <summary>Publishes observed TwinCAT logical-tag values through a resilient MQTT client.</summary>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="tagNames">The logical tag names to observe.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFormatter">Converts a logical tag value into MQTT payload text.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcLogicalTags(
            string topic,
            IReadOnlyCollection<string> tagNames,
            TwinCatLogicalTagClient tags,
            Func<LogicalTagValue, string> payloadFormatter)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tagNames);
            ArgumentNullException.ThrowIfNull(tags);
            ArgumentNullException.ThrowIfNull(payloadFormatter);

            return client.PublishMessage(TwinCatBridgeMessages.Create(tags.ObserveMany(tagNames), topic, payloadFormatter));
        }

        /// <summary>Reads TwinCAT logical tags and publishes each read result through a resilient MQTT client.</summary>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="tagNames">The logical tag names to read.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFormatter">Converts a logical tag operation result into MQTT payload text.</param>
        /// <returns>A sequence of resilient MQTT publish results.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishTcLogicalTagReads(
            string topic,
            IReadOnlyCollection<string> tagNames,
            TwinCatLogicalTagClient tags,
            Func<TagOperationResult<LogicalTagValue>, string> payloadFormatter)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tagNames);
            ArgumentNullException.ThrowIfNull(tags);
            ArgumentNullException.ThrowIfNull(payloadFormatter);

            return client.PublishMessage(
                TwinCatBridgeMessages.Create(
                    Signal.FromAsync(cancellationToken => ReadLogicalTagsAsync(tags, tagNames, cancellationToken))
                        .SelectMany(CreateLogicalTagResultEnumerator()),
                    topic,
                    payloadFormatter));
        }

        /// <summary>Subscribes to an MQTT topic and writes parsed values to one or more TwinCAT logical tags.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into logical tag values. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcLogicalTags(
            string topic,
            TwinCatLogicalTagClient tags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory) =>
            client.SubscribeTcLogicalTags(topic, tags, payloadFactory, null);

        /// <summary>Subscribes to an MQTT topic and writes parsed values to a TwinCAT logical tag.</summary>
        /// <typeparam name="T">The logical tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tagName">The logical tag to update.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a logical tag value. A rejected payload is written to the trace
        /// listeners and the next payload is processed.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcLogicalTag<T>(
            string topic,
            string tagName,
            TwinCatLogicalTagClient tags,
            Func<string, T> payloadFactory) =>
            client.SubscribeTcLogicalTag(topic, tagName, tags, payloadFactory, null);
    }

    /// <summary>Creates an observable that performs one scalar ADS read for each subscription.</summary>
    /// <typeparam name="T">The expected read value type.</typeparam>
    /// <param name="plc">The configured TwinCAT client.</param>
    /// <param name="plcVariable">The variable to read.</param>
    /// <param name="id">The optional correlation identifier.</param>
    /// <returns>A one-value read response sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<T> ReadOnce<T>(IRxTcAdsClient plc, string plcVariable, string? id) =>
        Signal.Create<T>(observer =>
        {
            var subscription = ObserveReadAnswers<T>(plc, plcVariable, id)
                .Take(1)
                .Subscribe(observer);
            try
            {
                if (id is null)
                {
                    plc.Read(plcVariable);
                }
                else
                {
                    plc.Read(plcVariable, id);
                }
            }
            catch
            {
                subscription.Dispose();
                throw;
            }

            return subscription;
        });

    /// <summary>Creates an observable that performs one array or string ADS read for each subscription.</summary>
    /// <typeparam name="T">The expected read value type.</typeparam>
    /// <param name="plc">The configured TwinCAT client.</param>
    /// <param name="plcVariable">The variable to read.</param>
    /// <param name="arrayLength">The requested array or string length.</param>
    /// <param name="id">The optional correlation identifier.</param>
    /// <returns>A one-value read response sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<T> ReadOnce<T>(IRxTcAdsClient plc, string plcVariable, int arrayLength, string? id) =>
        Signal.Create<T>(observer =>
        {
            var subscription = ObserveReadAnswers<T>(plc, plcVariable, id)
                .Take(1)
                .Subscribe(observer);
            try
            {
                if (id is null)
                {
                    plc.Read(plcVariable, arrayLength);
                }
                else
                {
                    plc.Read(plcVariable, arrayLength, id);
                }
            }
            catch
            {
                subscription.Dispose();
                throw;
            }

            return subscription;
        });

    /// <summary>Converts a non-null TwinCAT value to the requested type.</summary>
    /// <typeparam name="T">The requested TwinCAT value type.</typeparam>
    /// <param name="value">The untyped TwinCAT value.</param>
    /// <returns>The typed TwinCAT value.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>value is null</c>.</exception>
    internal static T ConvertObservedValue<T>(object? value)
    {
        if (value is null)
        {
            throw new InvalidOperationException(NullObservedValueMessage);
        }

        return (T)value;
    }

    /// <summary>Converts a non-null TwinCAT value to its MQTT payload text.</summary>
    /// <typeparam name="T">The TwinCAT value type.</typeparam>
    /// <param name="value">The typed TwinCAT value.</param>
    /// <returns>The MQTT payload text.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>value is null</c>.</exception>
    internal static string ConvertPayloadToString<T>(T value)
    {
        if (value is null)
        {
            throw new InvalidOperationException(NullObservedValueMessage);
        }

        return TwinCatPayloadFormatter.Format(value);
    }

    /// <summary>Ensures a payload factory produced a value that can be written to TwinCAT.</summary>
    /// <typeparam name="T">The payload value type.</typeparam>
    /// <param name="value">The payload factory result.</param>
    /// <returns>The non-null value to write.</returns>
    /// <exception cref="InvalidOperationException">The payload factory returned null.</exception>
    internal static object RequireWriteValue<T>(T value) =>
        value is not null
            ? value
            : throw new InvalidOperationException("The converted TwinCAT value cannot be null.");

    /// <summary>Creates the messages of observed values and skips values that have another type or cannot be formatted.</summary>
    /// <typeparam name="T">The expected value type.</typeparam>
    /// <param name="values">The untyped observed values.</param>
    /// <param name="topic">The MQTT topic.</param>
    /// <returns>The messages to publish.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(string Topic, string Payload)> CreateMessages<T>(IObservable<object?> values, string topic) =>
        TwinCatBridgeMessages.Create(values, topic, static value => ConvertPayloadToString(ConvertObservedValue<T>(value)));

    /// <summary>Observes the answers to the reads of one variable.</summary>
    /// <typeparam name="T">The expected read value type.</typeparam>
    /// <param name="plc">The configured TwinCAT client.</param>
    /// <param name="plcVariable">The variable to read.</param>
    /// <param name="id">The optional correlation identifier. TwinCAT answers a read without identifier with a null identifier.</param>
    /// <returns>The answered values.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<T> ObserveReadAnswers<T>(IRxTcAdsClient plc, string plcVariable, string? id) =>
        plc.DataReceived
            .Where(answer => answer.Data is not null
                && string.Equals(answer.Id ?? string.Empty, id ?? string.Empty, StringComparison.Ordinal)
                && string.Equals(answer.Variable, plcVariable, StringComparison.OrdinalIgnoreCase))
            .Select(static answer => ConvertObservedValue<T>(answer.Data));

    /// <summary>Reads a batch of logical tags without exposing an optional cancellation token in the bridge API.</summary>
    /// <param name="tags">The configured logical-tag client.</param>
    /// <param name="tagNames">The tag names to read.</param>
    /// <param name="cancellationToken">A token that cancels the read operation.</param>
    /// <returns>The logical tag read results.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<IReadOnlyList<TagOperationResult<LogicalTagValue>>> ReadLogicalTagsAsync(
        TwinCatLogicalTagClient tags,
        IReadOnlyCollection<string> tagNames,
        CancellationToken cancellationToken) =>
        tags.ReadManyAsync(tagNames, cancellationToken);

    /// <summary>Creates the logical tag result enumerator used by read publishers.</summary>
    /// <returns>The logical tag result enumerator.</returns>
    private static Func<
        IReadOnlyList<TagOperationResult<LogicalTagValue>>,
        IObservable<TagOperationResult<LogicalTagValue>>> CreateLogicalTagResultEnumerator() =>
        new(EnumerateLogicalTagResults);

    /// <summary>Converts a logical-tag result batch into individual observable results.</summary>
    /// <param name="results">The batch returned by the logical-tag client.</param>
    /// <returns>The individual logical-tag operation results.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<TagOperationResult<LogicalTagValue>> EnumerateLogicalTagResults(
        IReadOnlyList<TagOperationResult<LogicalTagValue>> results) =>
        Signal.FromEnumerable(results);

    /// <summary>Writes one structure value while retaining the underlying TwinCAT bulk write integration point.</summary>
    /// <typeparam name="T">The payload value type.</typeparam>
    /// <param name="structure">The structure table to update.</param>
    /// <param name="memberName">The structure member name.</param>
    /// <param name="payloadFactory">The payload parser.</param>
    /// <param name="payload">The inbound MQTT payload.</param>
    [RequiresUnreferencedCode(StructureWriteReflection)]
    private static void WriteStructureValue<T>(
        HashTableRx structure,
        string memberName,
        Func<string, T> payloadFactory,
        string payload)
    {
        var value = RequireWriteValue(payloadFactory(payload));
        if (!TwinCatRxExtensions.WriteValues(structure, values => values[memberName] = value))
        {
            structure[memberName] = value;
        }
    }
}
