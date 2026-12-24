// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <content>Provides the MQTT-to-TwinCAT writers that report failures.</content>
public static partial class CreateExtensions
{
    /// <summary>Explains why structure writes are not compatible with trimming.</summary>
    internal const string StructureWriteReflection = "The TwinCAT driver reads and writes the structure members with reflection.";

    /// <summary>Provides failure-reporting TwinCAT writers for standard MQTT clients.</summary>
    /// <param name="client">The observable sequence of MQTT clients.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Writes received values to a TwinCAT PLC variable and reports every payload that was not written.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plcVariable">The PLC variable to update.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a PLC variable value.</param>
        /// <param name="onError">Receives source and conversion failures, or <see langword="null"/> to write them to the trace
        /// listeners. The TwinCAT connection reports rejected ADS writes through its own <c>ErrorReceived</c> sequence.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        public IDisposable SubscribeTcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic).Subscribe(
                new TwinCatWriteObserver(payload => plc.Write(plcVariable, RequireWriteValue(payloadFactory(payload))), onError));
        }

        /// <summary>Writes received values with a correlation identifier and reports every payload that was not written.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plcVariable">The PLC variable to update.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="id">The write correlation identifier.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a PLC variable value.</param>
        /// <param name="onError">Receives source and conversion failures, or <see langword="null"/> to write them to the trace
        /// listeners. The TwinCAT connection reports rejected ADS writes through its own <c>ErrorReceived</c> sequence.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        public IDisposable SubscribeTcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            string id,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic).Subscribe(
                new TwinCatWriteObserver(payload => plc.Write(plcVariable, RequireWriteValue(payloadFactory(payload)), id), onError));
        }

        /// <summary>Writes received values to a TwinCAT hash-table member and reports every payload that was not written.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="memberName">The hash-table member to update.</param>
        /// <param name="structure">The configured hash table or TwinCAT structure table.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a member value.</param>
        /// <param name="onError">Receives source, conversion and write failures, or <see langword="null"/> to write them to the
        /// trace listeners.</param>
        /// <returns>A disposable that ends the MQTT-to-hash subscription.</returns>
        public IDisposable SubscribeTcStructMember<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(memberName);
            ArgumentNullException.ThrowIfNull(structure);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic).Subscribe(
                new TwinCatWriteObserver(payload => structure[memberName] = RequireWriteValue(payloadFactory(payload)), onError));
        }

        /// <summary>Writes received values through a copy of a TwinCAT structure and reports every payload that was not written.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="memberName">The structure member to update.</param>
        /// <param name="structure">The configured TwinCAT structure table.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a member value.</param>
        /// <param name="onError">Receives source, conversion and write failures, or <see langword="null"/> to write them to the
        /// trace listeners.</param>
        /// <returns>A disposable that ends the MQTT-to-structure subscription.</returns>
        [RequiresUnreferencedCode(StructureWriteReflection)]
        public IDisposable SubscribeTcStructWrite<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(memberName);
            ArgumentNullException.ThrowIfNull(structure);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic).Subscribe(
                new TwinCatWriteObserver(payload => WriteStructureValue(structure, memberName, payloadFactory, payload), onError));
        }

        /// <summary>Writes parsed values to a TwinCAT logical tag in message order and reports every payload that was not written.</summary>
        /// <typeparam name="T">The logical tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tagName">The logical tag to update.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a logical tag value.</param>
        /// <param name="onError">Receives source, conversion and write failures, or <see langword="null"/> to write them to the
        /// trace listeners.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        /// <remarks>A write the PLC does not confirm within 10 seconds is reported as a <see cref="TimeoutException"/>.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcLogicalTag<T>(
            string topic,
            string tagName,
            TwinCatLogicalTagClient tags,
            Func<string, T> payloadFactory,
            Action<Exception>? onError) =>
            client.SubscribeTcLogicalTag(topic, tagName, tags, payloadFactory, onError, TwinCatLogicalTagWriter.DefaultWriteTimeout);

        /// <summary>Writes parsed values to a TwinCAT logical tag in message order with a time limit for every write.</summary>
        /// <typeparam name="T">The logical tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tagName">The logical tag to update.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a logical tag value.</param>
        /// <param name="onError">Receives source, conversion and write failures, or <see langword="null"/> to write them to the
        /// trace listeners.</param>
        /// <param name="writeTimeout">The time the PLC has to confirm one write, or <see cref="Timeout.InfiniteTimeSpan"/>. A write
        /// that takes longer is reported as a <see cref="TimeoutException"/> and the next message is written.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The timeout is neither positive nor infinite.</exception>
        public IDisposable SubscribeTcLogicalTag<T>(
            string topic,
            string tagName,
            TwinCatLogicalTagClient tags,
            Func<string, T> payloadFactory,
            Action<Exception>? onError,
            TimeSpan writeTimeout)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tagName);
            ArgumentNullException.ThrowIfNull(tags);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeTcLogicalTags(topic, tags, CreateTagValueFactory(tagName, payloadFactory), onError, writeTimeout);
        }

        /// <summary>Writes parsed values to TwinCAT logical tags in message order and reports every payload that was not written.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into logical tag values.</param>
        /// <param name="onError">Receives source and conversion failures and one failure for each message with rejected tags, or
        /// <see langword="null"/> to write them to the trace listeners.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        /// <remarks>Values the PLC does not confirm within 10 seconds are reported as a <see cref="TimeoutException"/>.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcLogicalTags(
            string topic,
            TwinCatLogicalTagClient tags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory,
            Action<Exception>? onError) =>
            client.SubscribeTcLogicalTags(topic, tags, payloadFactory, onError, TwinCatLogicalTagWriter.DefaultWriteTimeout);

        /// <summary>Writes parsed values to TwinCAT logical tags in message order with a time limit for every message.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into logical tag values.</param>
        /// <param name="onError">Receives source and conversion failures and one failure for each message with rejected tags, or
        /// <see langword="null"/> to write them to the trace listeners.</param>
        /// <param name="writeTimeout">The time the PLC has to confirm the values of one message, or
        /// <see cref="Timeout.InfiniteTimeSpan"/>. Values that take longer are reported as a <see cref="TimeoutException"/> and the
        /// next message is written.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The timeout is neither positive nor infinite.</exception>
        public IDisposable SubscribeTcLogicalTags(
            string topic,
            TwinCatLogicalTagClient tags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory,
            Action<Exception>? onError,
            TimeSpan writeTimeout)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tags);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return TwinCatLogicalTagWriter.Subscribe(
                client.SubscribeToNewMessages(topic),
                tags,
                payloadFactory,
                onError,
                writeTimeout,
                TimeProvider.System);
        }
    }

    /// <summary>Provides failure-reporting TwinCAT writers for resilient MQTT clients.</summary>
    /// <param name="client">The observable sequence of resilient MQTT clients.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Writes received values to a TwinCAT PLC variable and reports every payload that was not written.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plcVariable">The PLC variable to update.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a PLC variable value.</param>
        /// <param name="onError">Receives source and conversion failures, or <see langword="null"/> to write them to the trace
        /// listeners. The TwinCAT connection reports rejected ADS writes through its own <c>ErrorReceived</c> sequence.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        public IDisposable SubscribeTcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic).Subscribe(
                new TwinCatWriteObserver(payload => plc.Write(plcVariable, RequireWriteValue(payloadFactory(payload))), onError));
        }

        /// <summary>Writes received values with a correlation identifier and reports every payload that was not written.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="plcVariable">The PLC variable to update.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="id">The write correlation identifier.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a PLC variable value.</param>
        /// <param name="onError">Receives source and conversion failures, or <see langword="null"/> to write them to the trace
        /// listeners. The TwinCAT connection reports rejected ADS writes through its own <c>ErrorReceived</c> sequence.</param>
        /// <returns>A disposable that ends the MQTT-to-PLC subscription.</returns>
        public IDisposable SubscribeTcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            string id,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(plcVariable);
            ArgumentNullException.ThrowIfNull(plc);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic).Subscribe(
                new TwinCatWriteObserver(payload => plc.Write(plcVariable, RequireWriteValue(payloadFactory(payload)), id), onError));
        }

        /// <summary>Writes received values to a TwinCAT hash-table member and reports every payload that was not written.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="memberName">The hash-table member to update.</param>
        /// <param name="structure">The configured hash table or TwinCAT structure table.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a member value.</param>
        /// <param name="onError">Receives source, conversion and write failures, or <see langword="null"/> to write them to the
        /// trace listeners.</param>
        /// <returns>A disposable that ends the MQTT-to-hash subscription.</returns>
        public IDisposable SubscribeTcStructMember<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(memberName);
            ArgumentNullException.ThrowIfNull(structure);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic).Subscribe(
                new TwinCatWriteObserver(payload => structure[memberName] = RequireWriteValue(payloadFactory(payload)), onError));
        }

        /// <summary>Writes received values through a copy of a TwinCAT structure and reports every payload that was not written.</summary>
        /// <typeparam name="T">The structure member value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="memberName">The structure member to update.</param>
        /// <param name="structure">The configured TwinCAT structure table.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a member value.</param>
        /// <param name="onError">Receives source, conversion and write failures, or <see langword="null"/> to write them to the
        /// trace listeners.</param>
        /// <returns>A disposable that ends the MQTT-to-structure subscription.</returns>
        [RequiresUnreferencedCode(StructureWriteReflection)]
        public IDisposable SubscribeTcStructWrite<T>(
            string topic,
            string memberName,
            HashTableRx structure,
            Func<string, T> payloadFactory,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(memberName);
            ArgumentNullException.ThrowIfNull(structure);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeToNewMessages(topic).Subscribe(
                new TwinCatWriteObserver(payload => WriteStructureValue(structure, memberName, payloadFactory, payload), onError));
        }

        /// <summary>Writes parsed values to a TwinCAT logical tag in message order and reports every payload that was not written.</summary>
        /// <typeparam name="T">The logical tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tagName">The logical tag to update.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a logical tag value.</param>
        /// <param name="onError">Receives source, conversion and write failures, or <see langword="null"/> to write them to the
        /// trace listeners.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        /// <remarks>A write the PLC does not confirm within 10 seconds is reported as a <see cref="TimeoutException"/>.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcLogicalTag<T>(
            string topic,
            string tagName,
            TwinCatLogicalTagClient tags,
            Func<string, T> payloadFactory,
            Action<Exception>? onError) =>
            client.SubscribeTcLogicalTag(topic, tagName, tags, payloadFactory, onError, TwinCatLogicalTagWriter.DefaultWriteTimeout);

        /// <summary>Writes parsed values to a TwinCAT logical tag in message order with a time limit for every write.</summary>
        /// <typeparam name="T">The logical tag value type.</typeparam>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tagName">The logical tag to update.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into a logical tag value.</param>
        /// <param name="onError">Receives source, conversion and write failures, or <see langword="null"/> to write them to the
        /// trace listeners.</param>
        /// <param name="writeTimeout">The time the PLC has to confirm one write, or <see cref="Timeout.InfiniteTimeSpan"/>. A write
        /// that takes longer is reported as a <see cref="TimeoutException"/> and the next message is written.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The timeout is neither positive nor infinite.</exception>
        public IDisposable SubscribeTcLogicalTag<T>(
            string topic,
            string tagName,
            TwinCatLogicalTagClient tags,
            Func<string, T> payloadFactory,
            Action<Exception>? onError,
            TimeSpan writeTimeout)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tagName);
            ArgumentNullException.ThrowIfNull(tags);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return client.SubscribeTcLogicalTags(topic, tags, CreateTagValueFactory(tagName, payloadFactory), onError, writeTimeout);
        }

        /// <summary>Writes parsed values to TwinCAT logical tags in message order and reports every payload that was not written.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into logical tag values.</param>
        /// <param name="onError">Receives source and conversion failures and one failure for each message with rejected tags, or
        /// <see langword="null"/> to write them to the trace listeners.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        /// <remarks>Values the PLC does not confirm within 10 seconds are reported as a <see cref="TimeoutException"/>.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeTcLogicalTags(
            string topic,
            TwinCatLogicalTagClient tags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory,
            Action<Exception>? onError) =>
            client.SubscribeTcLogicalTags(topic, tags, payloadFactory, onError, TwinCatLogicalTagWriter.DefaultWriteTimeout);

        /// <summary>Writes parsed values to TwinCAT logical tags in message order with a time limit for every message.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="tags">The configured TwinCAT logical-tag client.</param>
        /// <param name="payloadFactory">Converts an MQTT payload into logical tag values.</param>
        /// <param name="onError">Receives source and conversion failures and one failure for each message with rejected tags, or
        /// <see langword="null"/> to write them to the trace listeners.</param>
        /// <param name="writeTimeout">The time the PLC has to confirm the values of one message, or
        /// <see cref="Timeout.InfiniteTimeSpan"/>. Values that take longer are reported as a <see cref="TimeoutException"/> and the
        /// next message is written.</param>
        /// <returns>A disposable that ends the MQTT-to-logical-tag subscription.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The timeout is neither positive nor infinite.</exception>
        public IDisposable SubscribeTcLogicalTags(
            string topic,
            TwinCatLogicalTagClient tags,
            Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory,
            Action<Exception>? onError,
            TimeSpan writeTimeout)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(topic);
            ArgumentNullException.ThrowIfNull(tags);
            ArgumentNullException.ThrowIfNull(payloadFactory);

            return TwinCatLogicalTagWriter.Subscribe(
                client.SubscribeToNewMessages(topic),
                tags,
                payloadFactory,
                onError,
                writeTimeout,
                TimeProvider.System);
        }
    }

    /// <summary>Creates a converter from a payload to the value of one logical tag.</summary>
    /// <typeparam name="T">The logical tag value type.</typeparam>
    /// <param name="tagName">The logical tag to update.</param>
    /// <param name="payloadFactory">Converts an MQTT payload into a logical tag value.</param>
    /// <returns>The converter.</returns>
    private static Func<string, IReadOnlyCollection<LogicalTagValue>> CreateTagValueFactory<T>(
        string tagName,
        Func<string, T> payloadFactory) =>
        payload =>
        [
            new(tagName, RequireWriteValue(payloadFactory(payload)), TimeProvider.System.GetUtcNow(), DefaultLogicalTagQuality),
        ];
}
