// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.SerialPort.Reactive;
#else
namespace MQTTnet.Rx.SerialPort;
#endif

/// <summary>Provides reactive MQTT and serial-port bridge operations.</summary>
public static class SerialPortMqttExtensions
{
    /// <summary>Provides serial-port bridge operations for MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Publishes framed serial-port payloads to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives framed payloads.</param>
        /// <param name="serialPort">The serial port that supplies received data.</param>
        /// <param name="startsWith">The observable sequence that identifies frame starts.</param>
        /// <param name="endsWith">The observable sequence that identifies frame ends.</param>
        /// <param name="timeOut">The maximum time to wait for a complete frame.</param>
        /// <returns>The result of each MQTT publish operation.</returns>
        public IObservable<MqttClientPublishResult> PublishSerialPort(
            string topic,
            ISerialPortRx serialPort,
            IObservable<char> startsWith,
            IObservable<char> endsWith,
            int timeOut)
        {
            ArgumentNullException.ThrowIfNull(serialPort);
            return PublishSerialPortCore(client, topic, serialPort, startsWith, endsWith, timeOut);
        }

        /// <summary>Writes matching MQTT payloads as serial-port lines.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the lines.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to a serial-port line.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWriteLine(
            string topic,
            ISerialPortRx serialPort,
            Func<string, string> payloadFactory) =>
            client.SubscribeSerialPortWriteLine(topic, serialPort, payloadFactory, null);

        /// <summary>Writes matching MQTT payloads as serial-port lines and reports failures.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the lines.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to a serial-port line.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWriteLine(
            string topic,
            ISerialPortRx serialPort,
            Func<string, string> payloadFactory,
            Action<Exception>? onError) =>
            SubscribeSerialPortWriteCore(
                client,
                topic,
                serialPort,
                payloadFactory,
                static (port, payload) => port.WriteLine(payload),
                onError);

        /// <summary>Writes matching MQTT payloads as serial-port text.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the text.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to serial-port text.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWrite(
            string topic,
            ISerialPortRx serialPort,
            Func<string, string> payloadFactory) =>
            client.SubscribeSerialPortWrite(topic, serialPort, payloadFactory, null);

        /// <summary>Writes matching MQTT payloads as serial-port text and reports failures.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the text.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to serial-port text.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWrite(
            string topic,
            ISerialPortRx serialPort,
            Func<string, string> payloadFactory,
            Action<Exception>? onError) =>
            SubscribeSerialPortWriteCore(
                client,
                topic,
                serialPort,
                payloadFactory,
                static (port, payload) => port.Write(payload),
                onError);

        /// <summary>Writes matching MQTT payloads as serial-port bytes.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the bytes.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to serial-port bytes.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWrite(
            string topic,
            ISerialPortRx serialPort,
            Func<string, byte[]> payloadFactory) =>
            client.SubscribeSerialPortWrite(topic, serialPort, payloadFactory, null);

        /// <summary>Writes matching MQTT payloads as serial-port bytes and reports failures.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the bytes.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to serial-port bytes.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWrite(
            string topic,
            ISerialPortRx serialPort,
            Func<string, byte[]> payloadFactory,
            Action<Exception>? onError) =>
            SubscribeSerialPortWriteCore(
                client,
                topic,
                serialPort,
                payloadFactory,
                static (port, payload) => port.Write(payload),
                onError);

        /// <summary>Publishes serial-port lines to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives the line payloads.</param>
        /// <param name="serialPort">The serial port that supplies received lines.</param>
        /// <returns>The result of each MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> PublishSerialPortLines(
            string topic,
            ISerialPortRx serialPort) =>
            PublishSerialPortLinesCore(client, topic, serialPort);

        /// <summary>Publishes serial-port byte buffers to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives the byte payloads.</param>
        /// <param name="serialPort">The serial port that supplies received bytes.</param>
        /// <returns>The result of each MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> PublishSerialPortBytes(
            string topic,
            ISerialPortRx serialPort) =>
            PublishSerialPortBytesCore(client, topic, serialPort);

        /// <summary>Publishes serial-port byte buffers as formatted MQTT string payloads.</summary>
        /// <param name="topic">The MQTT topic that receives the formatted byte payloads.</param>
        /// <param name="serialPort">The serial port that supplies received bytes.</param>
        /// <param name="payloadFormatter">Formats each byte buffer.</param>
        /// <returns>The result of each MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> PublishSerialPortBytes(
            string topic,
            ISerialPortRx serialPort,
            Func<byte, string> payloadFormatter) =>
            PublishSerialPortBytesCore(client, topic, serialPort, payloadFormatter);

        /// <summary>Publishes serial-port error notifications to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives error payloads.</param>
        /// <param name="serialPort">The serial port that supplies errors.</param>
        /// <returns>The result of each MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> PublishSerialPortErrors(
            string topic,
            ISerialPortRx serialPort) =>
            PublishSerialPortErrorsCore(client, topic, serialPort, static error => error.ToString());

        /// <summary>Publishes serial-port error notifications to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives error payloads.</param>
        /// <param name="serialPort">The serial port that supplies errors.</param>
        /// <param name="payloadFormatter">Formats each error event.</param>
        /// <returns>The result of each MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> PublishSerialPortErrors(
            string topic,
            ISerialPortRx serialPort,
            Func<Exception, string> payloadFormatter) =>
            PublishSerialPortErrorsCore(client, topic, serialPort, payloadFormatter);

        /// <summary>Publishes serial-port open-state changes to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives open-state payloads.</param>
        /// <param name="serialPort">The serial port that supplies open-state changes.</param>
        /// <returns>The result of each MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttClientPublishResult> PublishSerialPortOpenState(
            string topic,
            ISerialPortRx serialPort) =>
            PublishSerialPortOpenStateCore(client, topic, serialPort);

    }

    /// <summary>Provides serial-port bridge operations for resilient MQTT client sequences.</summary>
    /// <param name="client">The resilient MQTT client sequence used by the bridge.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Publishes framed serial-port payloads to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives framed payloads.</param>
        /// <param name="serialPort">The serial port that supplies received data.</param>
        /// <param name="startsWith">The observable sequence that identifies frame starts.</param>
        /// <param name="endsWith">The observable sequence that identifies frame ends.</param>
        /// <param name="timeOut">The maximum time to wait for a complete frame.</param>
        /// <returns>The result of each resilient MQTT publish operation.</returns>
        public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPort(
            string topic,
            ISerialPortRx serialPort,
            IObservable<char> startsWith,
            IObservable<char> endsWith,
            int timeOut)
        {
            ArgumentNullException.ThrowIfNull(serialPort);
            return PublishSerialPortCore(client, topic, serialPort, startsWith, endsWith, timeOut);
        }

        /// <summary>Writes matching MQTT payloads as serial-port lines.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the lines.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to a serial-port line.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWriteLine(
            string topic,
            ISerialPortRx serialPort,
            Func<string, string> payloadFactory) =>
            client.SubscribeSerialPortWriteLine(topic, serialPort, payloadFactory, null);

        /// <summary>Writes matching MQTT payloads as serial-port lines and reports failures.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the lines.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to a serial-port line.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWriteLine(
            string topic,
            ISerialPortRx serialPort,
            Func<string, string> payloadFactory,
            Action<Exception>? onError) =>
            SubscribeSerialPortWriteCore(
                client,
                topic,
                serialPort,
                payloadFactory,
                static (port, payload) => port.WriteLine(payload),
                onError);

        /// <summary>Writes matching MQTT payloads as serial-port text.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the text.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to serial-port text.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWrite(
            string topic,
            ISerialPortRx serialPort,
            Func<string, string> payloadFactory) =>
            client.SubscribeSerialPortWrite(topic, serialPort, payloadFactory, null);

        /// <summary>Writes matching MQTT payloads as serial-port text and reports failures.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the text.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to serial-port text.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWrite(
            string topic,
            ISerialPortRx serialPort,
            Func<string, string> payloadFactory,
            Action<Exception>? onError) =>
            SubscribeSerialPortWriteCore(
                client,
                topic,
                serialPort,
                payloadFactory,
                static (port, payload) => port.Write(payload),
                onError);

        /// <summary>Writes matching MQTT payloads as serial-port bytes.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the bytes.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to serial-port bytes.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWrite(
            string topic,
            ISerialPortRx serialPort,
            Func<string, byte[]> payloadFactory) =>
            client.SubscribeSerialPortWrite(topic, serialPort, payloadFactory, null);

        /// <summary>Writes matching MQTT payloads as serial-port bytes and reports failures.</summary>
        /// <param name="topic">The MQTT topic to subscribe to.</param>
        /// <param name="serialPort">The serial port that receives the bytes.</param>
        /// <param name="payloadFactory">Converts each MQTT payload to serial-port bytes.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeSerialPortWrite(
            string topic,
            ISerialPortRx serialPort,
            Func<string, byte[]> payloadFactory,
            Action<Exception>? onError) =>
            SubscribeSerialPortWriteCore(
                client,
                topic,
                serialPort,
                payloadFactory,
                static (port, payload) => port.Write(payload),
                onError);

        /// <summary>Publishes serial-port lines to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives the line payloads.</param>
        /// <param name="serialPort">The serial port that supplies received lines.</param>
        /// <returns>The result of each resilient MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortLines(
            string topic,
            ISerialPortRx serialPort) =>
            PublishSerialPortLinesCore(client, topic, serialPort);

        /// <summary>Publishes serial-port byte buffers to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives the byte payloads.</param>
        /// <param name="serialPort">The serial port that supplies received bytes.</param>
        /// <returns>The result of each resilient MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortBytes(
            string topic,
            ISerialPortRx serialPort) =>
            PublishSerialPortBytesCore(client, topic, serialPort);

        /// <summary>Publishes serial-port byte buffers as formatted MQTT string payloads.</summary>
        /// <param name="topic">The MQTT topic that receives the formatted byte payloads.</param>
        /// <param name="serialPort">The serial port that supplies received bytes.</param>
        /// <param name="payloadFormatter">Formats each byte buffer.</param>
        /// <returns>The result of each resilient MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortBytes(
            string topic,
            ISerialPortRx serialPort,
            Func<byte, string> payloadFormatter) =>
            PublishSerialPortBytesCore(client, topic, serialPort, payloadFormatter);

        /// <summary>Publishes serial-port error notifications to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives error payloads.</param>
        /// <param name="serialPort">The serial port that supplies errors.</param>
        /// <returns>The result of each resilient MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortErrors(
            string topic,
            ISerialPortRx serialPort) =>
            PublishSerialPortErrorsCore(client, topic, serialPort, static error => error.ToString());

        /// <summary>Publishes serial-port error notifications to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives error payloads.</param>
        /// <param name="serialPort">The serial port that supplies errors.</param>
        /// <param name="payloadFormatter">Formats each error event.</param>
        /// <returns>The result of each resilient MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortErrors(
            string topic,
            ISerialPortRx serialPort,
            Func<Exception, string> payloadFormatter) =>
            PublishSerialPortErrorsCore(client, topic, serialPort, payloadFormatter);

        /// <summary>Publishes serial-port open-state changes to an MQTT topic.</summary>
        /// <param name="topic">The MQTT topic that receives open-state payloads.</param>
        /// <param name="serialPort">The serial port that supplies open-state changes.</param>
        /// <returns>The result of each resilient MQTT publish operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortOpenState(
            string topic,
            ISerialPortRx serialPort) =>
            PublishSerialPortOpenStateCore(client, topic, serialPort);
    }

    /// <summary>Subscribes ordinary MQTT clients and forwards each transformed payload to a serial port.</summary>
    /// <typeparam name="TPayload">The transformed serial-port payload type.</typeparam>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic to subscribe to.</param>
    /// <param name="serialPort">The serial port that receives transformed payloads.</param>
    /// <param name="payloadFactory">Converts each MQTT payload to a serial-port payload.</param>
    /// <param name="write">Writes a transformed payload to the serial port.</param>
    /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it.</param>
    /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
    internal static IDisposable SubscribeSerialPortWriteCore<TPayload>(
        IObservable<IMqttClient> client,
        string topic,
        ISerialPortRx serialPort,
        Func<string, TPayload> payloadFactory,
        Action<ISerialPortRx, TPayload> write,
        Action<Exception>? onError)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(serialPort);
        ArgumentNullException.ThrowIfNull(payloadFactory);
        ArgumentNullException.ThrowIfNull(write);

        return new BridgeErrorReporter(onError).SubscribeWrites(
            client.SubscribeToTopic(topic),
            message => write(serialPort, payloadFactory(message.ApplicationMessage.ConvertPayloadToString())));
    }

    /// <summary>Subscribes resilient MQTT clients and forwards each transformed payload to a serial port.</summary>
    /// <typeparam name="TPayload">The transformed serial-port payload type.</typeparam>
    /// <param name="client">The resilient MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic to subscribe to.</param>
    /// <param name="serialPort">The serial port that receives transformed payloads.</param>
    /// <param name="payloadFactory">Converts each MQTT payload to a serial-port payload.</param>
    /// <param name="write">Writes a transformed payload to the serial port.</param>
    /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it.</param>
    /// <returns>A disposable that ends the MQTT-to-serial subscription.</returns>
    internal static IDisposable SubscribeSerialPortWriteCore<TPayload>(
        IObservable<IResilientMqttClient> client,
        string topic,
        ISerialPortRx serialPort,
        Func<string, TPayload> payloadFactory,
        Action<ISerialPortRx, TPayload> write,
        Action<Exception>? onError)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(serialPort);
        ArgumentNullException.ThrowIfNull(payloadFactory);
        ArgumentNullException.ThrowIfNull(write);

        return new BridgeErrorReporter(onError).SubscribeWrites(
            client.SubscribeToTopic(topic),
            message => write(serialPort, payloadFactory(message.ApplicationMessage.ConvertPayloadToString())));
    }

    /// <summary>Publishes framed serial-port data through ordinary MQTT clients.</summary>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives framed payloads.</param>
    /// <param name="serialPort">The serial port that supplies received data.</param>
    /// <param name="startsWith">The observable sequence that identifies frame starts.</param>
    /// <param name="endsWith">The observable sequence that identifies frame ends.</param>
    /// <param name="timeOut">The maximum time to wait for a complete frame.</param>
    /// <returns>The result of each MQTT publish operation.</returns>
    private static IObservable<MqttClientPublishResult> PublishSerialPortCore(
        IObservable<IMqttClient> client,
        string topic,
        ISerialPortRx serialPort,
        IObservable<char> startsWith,
        IObservable<char> endsWith,
        int timeOut)
    {
        ValidatePublishArguments(client, topic, serialPort, startsWith, endsWith);
        return client.PublishMessage(SerialPortApplicationMessageExtensions
            .Frames(serialPort, startsWith, endsWith, timeOut)
            .Select(payload => (topic, payload)));
    }

    /// <summary>Publishes framed serial-port data through resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives framed payloads.</param>
    /// <param name="serialPort">The serial port that supplies received data.</param>
    /// <param name="startsWith">The observable sequence that identifies frame starts.</param>
    /// <param name="endsWith">The observable sequence that identifies frame ends.</param>
    /// <param name="timeOut">The maximum time to wait for a complete frame.</param>
    /// <returns>The result of each resilient MQTT publish operation.</returns>
    private static IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortCore(
        IObservable<IResilientMqttClient> client,
        string topic,
        ISerialPortRx serialPort,
        IObservable<char> startsWith,
        IObservable<char> endsWith,
        int timeOut)
    {
        ValidatePublishArguments(client, topic, serialPort, startsWith, endsWith);
        return client.PublishMessage(SerialPortApplicationMessageExtensions
            .Frames(serialPort, startsWith, endsWith, timeOut)
            .Select(payload => (topic, payload)));
    }

    /// <summary>Publishes serial-port lines through ordinary MQTT clients.</summary>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives line payloads.</param>
    /// <param name="serialPort">The serial port that supplies received lines.</param>
    /// <returns>The result of each MQTT publish operation.</returns>
    private static IObservable<MqttClientPublishResult> PublishSerialPortLinesCore(
        IObservable<IMqttClient> client,
        string topic,
        ISerialPortRx serialPort)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        return client.PublishMessage(serialPort.Lines.Select(line => (topic, line)));
    }

    /// <summary>Publishes serial-port lines through resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives line payloads.</param>
    /// <param name="serialPort">The serial port that supplies received lines.</param>
    /// <returns>The result of each resilient MQTT publish operation.</returns>
    private static IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortLinesCore(
        IObservable<IResilientMqttClient> client,
        string topic,
        ISerialPortRx serialPort)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        return client.PublishMessage(serialPort.Lines.Select(line => (topic, line)));
    }

    /// <summary>Publishes serial-port byte buffers through ordinary MQTT clients.</summary>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives byte payloads.</param>
    /// <param name="serialPort">The serial port that supplies received bytes.</param>
    /// <returns>The result of each MQTT publish operation.</returns>
    private static IObservable<MqttClientPublishResult> PublishSerialPortBytesCore(
        IObservable<IMqttClient> client,
        string topic,
        ISerialPortRx serialPort)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        return client.PublishMessage(serialPort.DataReceivedBytes.Select(payload => (Topic: topic, Payload: (byte[])[payload])));
    }

    /// <summary>Publishes formatted serial-port byte buffers through ordinary MQTT clients.</summary>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives formatted byte payloads.</param>
    /// <param name="serialPort">The serial port that supplies received bytes.</param>
    /// <param name="payloadFormatter">Formats each byte buffer.</param>
    /// <returns>The result of each MQTT publish operation.</returns>
    private static IObservable<MqttClientPublishResult> PublishSerialPortBytesCore(
        IObservable<IMqttClient> client,
        string topic,
        ISerialPortRx serialPort,
        Func<byte, string> payloadFormatter)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        ArgumentNullException.ThrowIfNull(payloadFormatter);
        return client.PublishMessage(serialPort.DataReceivedBytes.Select(payload => (topic, payloadFormatter(payload))));
    }

    /// <summary>Publishes serial-port byte buffers through resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives byte payloads.</param>
    /// <param name="serialPort">The serial port that supplies received bytes.</param>
    /// <returns>The result of each resilient MQTT publish operation.</returns>
    private static IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortBytesCore(
        IObservable<IResilientMqttClient> client,
        string topic,
        ISerialPortRx serialPort)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        return client.PublishMessage(serialPort.DataReceivedBytes.Select(payload => (Topic: topic, Payload: (byte[])[payload])));
    }

    /// <summary>Publishes formatted serial-port byte buffers through resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives formatted byte payloads.</param>
    /// <param name="serialPort">The serial port that supplies received bytes.</param>
    /// <param name="payloadFormatter">Formats each byte buffer.</param>
    /// <returns>The result of each resilient MQTT publish operation.</returns>
    private static IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortBytesCore(
        IObservable<IResilientMqttClient> client,
        string topic,
        ISerialPortRx serialPort,
        Func<byte, string> payloadFormatter)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        ArgumentNullException.ThrowIfNull(payloadFormatter);
        return client.PublishMessage(serialPort.DataReceivedBytes.Select(payload => (topic, payloadFormatter(payload))));
    }

    /// <summary>Publishes serial-port errors through ordinary MQTT clients.</summary>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives error payloads.</param>
    /// <param name="serialPort">The serial port that supplies errors.</param>
    /// <param name="payloadFormatter">Formats each error event.</param>
    /// <returns>The result of each MQTT publish operation.</returns>
    private static IObservable<MqttClientPublishResult> PublishSerialPortErrorsCore(
        IObservable<IMqttClient> client,
        string topic,
        ISerialPortRx serialPort,
        Func<Exception, string> payloadFormatter)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        ArgumentNullException.ThrowIfNull(payloadFormatter);
        return client.PublishMessage(serialPort.ErrorReceived.Select(error => (topic, payloadFormatter(error))));
    }

    /// <summary>Publishes serial-port errors through resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives error payloads.</param>
    /// <param name="serialPort">The serial port that supplies errors.</param>
    /// <param name="payloadFormatter">Formats each error event.</param>
    /// <returns>The result of each resilient MQTT publish operation.</returns>
    private static IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortErrorsCore(
        IObservable<IResilientMqttClient> client,
        string topic,
        ISerialPortRx serialPort,
        Func<Exception, string> payloadFormatter)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        ArgumentNullException.ThrowIfNull(payloadFormatter);
        return client.PublishMessage(serialPort.ErrorReceived.Select(error => (topic, payloadFormatter(error))));
    }

    /// <summary>Publishes serial-port open-state changes through ordinary MQTT clients.</summary>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives open-state payloads.</param>
    /// <param name="serialPort">The serial port that supplies open-state changes.</param>
    /// <returns>The result of each MQTT publish operation.</returns>
    private static IObservable<MqttClientPublishResult> PublishSerialPortOpenStateCore(
        IObservable<IMqttClient> client,
        string topic,
        ISerialPortRx serialPort)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        return client.PublishMessage(serialPort.IsOpenObservable.Select(isOpen => (topic, isOpen.ToString())));
    }

    /// <summary>Publishes serial-port open-state changes through resilient MQTT clients.</summary>
    /// <param name="client">The resilient MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives open-state payloads.</param>
    /// <param name="serialPort">The serial port that supplies open-state changes.</param>
    /// <returns>The result of each resilient MQTT publish operation.</returns>
    private static IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortOpenStateCore(
        IObservable<IResilientMqttClient> client,
        string topic,
        ISerialPortRx serialPort)
    {
        ValidateSerialPortObservableArguments(client, topic, serialPort);
        return client.PublishMessage(serialPort.IsOpenObservable.Select(isOpen => (topic, isOpen.ToString())));
    }

    /// <summary>Validates serial-port observable publish arguments.</summary>
    /// <typeparam name="TClient">The MQTT client type.</typeparam>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives serial-port payloads.</param>
    /// <param name="serialPort">The serial port that supplies observed values.</param>
    private static void ValidateSerialPortObservableArguments<TClient>(
        IObservable<TClient> client,
        string topic,
        ISerialPortRx serialPort)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(serialPort);
    }

    /// <summary>Validates the required serial-port publishing arguments.</summary>
    /// <typeparam name="TClient">The MQTT client type.</typeparam>
    /// <param name="client">The MQTT client sequence used by the bridge.</param>
    /// <param name="topic">The MQTT topic that receives framed payloads.</param>
    /// <param name="serialPort">The serial port that supplies received data.</param>
    /// <param name="startsWith">The observable sequence that identifies frame starts.</param>
    /// <param name="endsWith">The observable sequence that identifies frame ends.</param>
    private static void ValidatePublishArguments<TClient>(
        IObservable<TClient> client,
        string topic,
        ISerialPortRx serialPort,
        IObservable<char> startsWith,
        IObservable<char> endsWith)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(serialPort);
        ArgumentNullException.ThrowIfNull(startsWith);
        ArgumentNullException.ThrowIfNull(endsWith);
    }
}
