// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization.Metadata;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <content>Provides the TwinCAT publishers that serialize values with generated JSON metadata.</content>
public static partial class ObservableAsyncCreateExtensions
{
    /// <summary>Provides JSON publishers for standard MQTT clients.</summary>
    /// <param name="client">The asynchronous observable sequence of MQTT clients.</param>
    extension(IObservableAsync<IMqttClient> client)
    {
        /// <summary>Publishes every value of a TwinCAT PLC variable as JSON that is described by generated metadata.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to observe.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="payloadTypeInfo">Describes the JSON payload, for example a property of a <c>JsonSerializerContext</c>. Its
        /// options must allow named floating point literals when values can be NaN or infinite.</param>
        /// <returns>An asynchronous sequence of MQTT publish results.</returns>
        /// <remarks>Unlike the overload without metadata, this overload needs no reflection and writes text as a JSON string.</remarks>
        public IObservableAsync<MqttClientPublishResult> PublishTcPlcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            JsonTypeInfo<T> payloadTypeInfo)
        {
            ArgumentNullException.ThrowIfNull(client);

            return client.ToObservable().PublishTcPlcTag(topic, plcVariable, plc, payloadTypeInfo).ToMqttAsyncSignal();
        }

        /// <summary>Reads a TwinCAT PLC variable when subscribed and publishes it as JSON that is described by generated metadata.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="payloadTypeInfo">Describes the JSON payload, for example a property of a <c>JsonSerializerContext</c>. Its
        /// options must allow named floating point literals when values can be NaN or infinite.</param>
        /// <returns>An asynchronous sequence of MQTT publish results.</returns>
        /// <remarks>Unlike the overload without metadata, this overload needs no reflection and writes text as a JSON string.</remarks>
        public IObservableAsync<MqttClientPublishResult> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            JsonTypeInfo<T> payloadTypeInfo)
        {
            ArgumentNullException.ThrowIfNull(client);

            return client.ToObservable().PublishTcPlcRead(topic, plcVariable, plc, payloadTypeInfo).ToMqttAsyncSignal();
        }
    }

    /// <summary>Provides JSON publishers for resilient MQTT clients.</summary>
    /// <param name="client">The asynchronous observable sequence of resilient MQTT clients.</param>
    extension(IObservableAsync<IResilientMqttClient> client)
    {
        /// <summary>Publishes every value of a TwinCAT PLC variable as JSON that is described by generated metadata.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to observe.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="payloadTypeInfo">Describes the JSON payload, for example a property of a <c>JsonSerializerContext</c>. Its
        /// options must allow named floating point literals when values can be NaN or infinite.</param>
        /// <returns>An asynchronous sequence of resilient MQTT publish results.</returns>
        /// <remarks>Unlike the overload without metadata, this overload needs no reflection and writes text as a JSON string.</remarks>
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            JsonTypeInfo<T> payloadTypeInfo)
        {
            ArgumentNullException.ThrowIfNull(client);

            return client.ToObservable().PublishTcPlcTag(topic, plcVariable, plc, payloadTypeInfo).ToMqttAsyncSignal();
        }

        /// <summary>Reads a TwinCAT PLC variable when subscribed and publishes it as JSON that is described by generated metadata.</summary>
        /// <typeparam name="T">The PLC variable value type.</typeparam>
        /// <param name="topic">The MQTT topic to publish to.</param>
        /// <param name="plcVariable">The PLC variable to read.</param>
        /// <param name="plc">The configured TwinCAT connection.</param>
        /// <param name="payloadTypeInfo">Describes the JSON payload, for example a property of a <c>JsonSerializerContext</c>. Its
        /// options must allow named floating point literals when values can be NaN or infinite.</param>
        /// <returns>An asynchronous sequence of resilient MQTT publish results.</returns>
        /// <remarks>Unlike the overload without metadata, this overload needs no reflection and writes text as a JSON string.</remarks>
        public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(
            string topic,
            string plcVariable,
            IRxTcAdsClient plc,
            JsonTypeInfo<T> payloadTypeInfo)
        {
            ArgumentNullException.ThrowIfNull(client);

            return client.ToObservable().PublishTcPlcRead(topic, plcVariable, plc, payloadTypeInfo).ToMqttAsyncSignal();
        }
    }
}
