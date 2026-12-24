// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
#if REACTIVE_SHIM
using IoT.Driver.Serial.Reactive;
using MQTTnet.Rx.SerialPort.Reactive;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using IoT.Driver.Serial;
using MQTTnet.Rx.SerialPort;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that MQTT-to-serial writes survive failed payloads and failed port writes.</summary>
public sealed class SerialPortBridgeWriteTests
{
    /// <summary>The MQTT topic that carries the values to write.</summary>
    private const string Topic = "serial/writes";

    /// <summary>The payload that the serial port rejects.</summary>
    private const string RejectedPayload = "rejected";

    /// <summary>The payload that the payload factory rejects.</summary>
    private const string MalformedPayload = "malformed";

    /// <summary>The first payload that is written.</summary>
    private const string FirstPayload = "first";

    /// <summary>The last payload that is written.</summary>
    private const string LastPayload = "last";

    /// <summary>The longest wait for an expected event.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a rejected payload or port write does not stop later writes or other subscribers.</summary>
    /// <param name="kind">The write operation.</param>
    /// <param name="clientKind">The client sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task Writes_ContinueAfterFailuresAsync([Matrix] SerialWriteKind kind, [Matrix] BridgeClientKind clientKind)
    {
        using var client = new TopicSender(clientKind);
        var written = new ValueRecorder<string>();
        var neighbour = new ValueRecorder<string>();
        var serial = CreatePort(written);
        using var writes = Subscribe(client, serial, kind, clientKind);
        using var other = client.Messages(Topic).Subscribe(
            message => neighbour.Add(message.ApplicationMessage.ConvertPayloadToString()));

        await SendAllAsync(client);

        await Assert.That(written.Values).IsEquivalentTo(ExpectedWrites(kind));
        await Assert.That(neighbour.Values).IsEquivalentTo([FirstPayload, MalformedPayload, RejectedPayload, LastPayload]);
    }

    /// <summary>Verifies that the callback receives each failure in order and that later messages are written.</summary>
    /// <param name="kind">The write operation.</param>
    /// <param name="clientKind">The client sequence.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task Failures_ReachCallbackAsync([Matrix] SerialWriteKind kind, [Matrix] BridgeClientKind clientKind)
    {
        using var client = new TopicSender(clientKind);
        var written = new ValueRecorder<string>();
        var errors = new ValueRecorder<Exception>();
        using var writes = Subscribe(client, CreatePort(written), kind, clientKind, errors.Add);

        await SendAllAsync(client);

        var payloadFailures = kind == SerialWriteKind.Payload ? 0 : 1;
        await Assert.That(written.Values).IsEquivalentTo(ExpectedWrites(kind));
        await Assert.That(errors.Values.Count).IsEqualTo(payloadFailures + 1);
        await Assert.That(errors.Values[0] is FormatException).IsEqualTo(payloadFailures == 1);
        await Assert.That(errors.Values[payloadFailures]).IsTypeOf<IOException>();
    }

    /// <summary>Verifies that failures are traced without a callback and when the callback itself fails.</summary>
    /// <param name="useCallback">Whether to use a callback that throws.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Failures_AreTracedAsync(bool useCallback)
    {
        using var trace = TraceRecorder.Start();
        using var client = new TopicSender(false);
        var text = $"serial failure {Guid.NewGuid()}";
        Action<Exception>? onError = useCallback ? _ => throw new InvalidOperationException(text) : null;
        Func<string, string> payloadFactory = _ => throw new FormatException(text);
        using var writes = client.Raw.SubscribeSerialPortWriteLine(Topic, Substitute.For<ISerialPortRx>(), payloadFactory, onError);

        await client.SendAsync(Topic, FirstPayload);

        await trace.WaitForTextAsync(useCallback ? $"{nameof(InvalidOperationException)}: {text}" : text, Timeout);
    }

    /// <summary>Creates a serial port that records writes and rejects one payload.</summary>
    /// <param name="written">Receives the written payloads.</param>
    /// <returns>The serial port.</returns>
    private static ISerialPortRx CreatePort(ValueRecorder<string> written)
    {
        var serial = Substitute.For<ISerialPortRx>();
        serial.When(static port => port.WriteLine(Arg.Any<string>())).Do(call => Record(call.Arg<string>()));
        serial.When(static port => port.Write(Arg.Any<string>())).Do(call => Record(call.Arg<string>()));
        serial.When(static port => port.Write(Arg.Any<byte[]>())).Do(call => Record(Encoding.UTF8.GetString(call.Arg<byte[]>())));
        serial.When(static port => port.Write(Arg.Any<ReadOnlyMemory<byte>>()))
            .Do(call => Record(Encoding.UTF8.GetString(call.Arg<ReadOnlyMemory<byte>>().Span)));
        return serial;

        void Record(string payload)
        {
            if (payload == RejectedPayload)
            {
                throw new IOException("port write failed");
            }

            written.Add(payload);
        }
    }

    /// <summary>Gets the payloads that reach the port.</summary>
    /// <param name="kind">The write operation.</param>
    /// <returns>The expected payloads.</returns>
    private static string[] ExpectedWrites(SerialWriteKind kind) => kind == SerialWriteKind.Payload
        ? [FirstPayload, MalformedPayload, LastPayload]
        : [FirstPayload, LastPayload];

    /// <summary>Sends every payload in order.</summary>
    /// <param name="client">The client that delivers the payloads.</param>
    /// <returns>A task that completes when every payload was handled.</returns>
    private static async Task SendAllAsync(TopicSender client)
    {
        await client.SendAsync(Topic, FirstPayload);
        await client.SendAsync(Topic, MalformedPayload);
        await client.SendAsync(Topic, RejectedPayload);
        await client.SendAsync(Topic, LastPayload);
    }

    /// <summary>Converts a payload to serial-port text.</summary>
    /// <param name="payload">The MQTT payload.</param>
    /// <returns>The serial-port text.</returns>
    /// <exception cref="FormatException">The payload is malformed.</exception>
    private static string ToText(string payload) =>
        payload == MalformedPayload ? throw new FormatException("payload rejected") : payload;

    /// <summary>Converts a payload to serial-port bytes.</summary>
    /// <param name="payload">The MQTT payload.</param>
    /// <returns>The serial-port bytes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte[] ToBytes(string payload) => Encoding.UTF8.GetBytes(ToText(payload));

    /// <summary>Starts a bridge without an error callback.</summary>
    /// <param name="client">The client that delivers the payloads.</param>
    /// <param name="serial">The serial port.</param>
    /// <param name="kind">The write operation.</param>
    /// <param name="clientKind">The client sequence.</param>
    /// <returns>The bridge subscription.</returns>
    private static IDisposable Subscribe(TopicSender client, ISerialPortRx serial, SerialWriteKind kind, BridgeClientKind clientKind) =>
        (kind, clientKind) switch
        {
            (SerialWriteKind.Line, BridgeClientKind.Standard) => client.Raw.SubscribeSerialPortWriteLine(Topic, serial, ToText),
            (SerialWriteKind.Line, BridgeClientKind.Resilient) => client.Resilient.SubscribeSerialPortWriteLine(Topic, serial, ToText),
            (SerialWriteKind.Line, BridgeClientKind.AsynchronousStandard) => client.AsynchronousRaw.SubscribeSerialPortWriteLine(Topic, serial, ToText),
            (SerialWriteKind.Line, _) => client.AsynchronousResilient.SubscribeSerialPortWriteLine(Topic, serial, ToText),
            (SerialWriteKind.Text, BridgeClientKind.Standard) => client.Raw.SubscribeSerialPortWrite(Topic, serial, ToText),
            (SerialWriteKind.Text, BridgeClientKind.Resilient) => client.Resilient.SubscribeSerialPortWrite(Topic, serial, ToText),
            (SerialWriteKind.Text, BridgeClientKind.AsynchronousStandard) => client.AsynchronousRaw.SubscribeSerialPortWrite(Topic, serial, ToText),
            (SerialWriteKind.Text, _) => client.AsynchronousResilient.SubscribeSerialPortWrite(Topic, serial, ToText),
            (SerialWriteKind.Bytes, BridgeClientKind.Standard) => client.Raw.SubscribeSerialPortWrite(Topic, serial, ToBytes),
            (SerialWriteKind.Bytes, BridgeClientKind.Resilient) => client.Resilient.SubscribeSerialPortWrite(Topic, serial, ToBytes),
            (SerialWriteKind.Bytes, BridgeClientKind.AsynchronousStandard) => client.AsynchronousRaw.SubscribeSerialPortWrite(Topic, serial, ToBytes),
            (SerialWriteKind.Bytes, _) => client.AsynchronousResilient.SubscribeSerialPortWrite(Topic, serial, ToBytes),
            (_, BridgeClientKind.Standard) => client.Raw.SubscribeSerialPortWriteBytes(Topic, serial),
            (_, BridgeClientKind.Resilient) => client.Resilient.SubscribeSerialPortWriteBytes(Topic, serial),
            (_, BridgeClientKind.AsynchronousStandard) => client.AsynchronousRaw.SubscribeSerialPortWriteBytes(Topic, serial),
            _ => client.AsynchronousResilient.SubscribeSerialPortWriteBytes(Topic, serial),
        };

    /// <summary>Starts a bridge with an error callback.</summary>
    /// <param name="client">The client that delivers the payloads.</param>
    /// <param name="serial">The serial port.</param>
    /// <param name="kind">The write operation.</param>
    /// <param name="clientKind">The client sequence.</param>
    /// <param name="onError">Receives each failure.</param>
    /// <returns>The bridge subscription.</returns>
    private static IDisposable Subscribe(
        TopicSender client,
        ISerialPortRx serial,
        SerialWriteKind kind,
        BridgeClientKind clientKind,
        Action<Exception> onError) =>
        (kind, clientKind) switch
        {
            (SerialWriteKind.Line, BridgeClientKind.Standard) => client.Raw.SubscribeSerialPortWriteLine(Topic, serial, ToText, onError),
            (SerialWriteKind.Line, BridgeClientKind.Resilient) => client.Resilient.SubscribeSerialPortWriteLine(Topic, serial, ToText, onError),
            (SerialWriteKind.Line, BridgeClientKind.AsynchronousStandard) => client.AsynchronousRaw.SubscribeSerialPortWriteLine(Topic, serial, ToText, onError),
            (SerialWriteKind.Line, _) => client.AsynchronousResilient.SubscribeSerialPortWriteLine(Topic, serial, ToText, onError),
            (SerialWriteKind.Text, BridgeClientKind.Standard) => client.Raw.SubscribeSerialPortWrite(Topic, serial, ToText, onError),
            (SerialWriteKind.Text, BridgeClientKind.Resilient) => client.Resilient.SubscribeSerialPortWrite(Topic, serial, ToText, onError),
            (SerialWriteKind.Text, BridgeClientKind.AsynchronousStandard) => client.AsynchronousRaw.SubscribeSerialPortWrite(Topic, serial, ToText, onError),
            (SerialWriteKind.Text, _) => client.AsynchronousResilient.SubscribeSerialPortWrite(Topic, serial, ToText, onError),
            (SerialWriteKind.Bytes, BridgeClientKind.Standard) => client.Raw.SubscribeSerialPortWrite(Topic, serial, ToBytes, onError),
            (SerialWriteKind.Bytes, BridgeClientKind.Resilient) => client.Resilient.SubscribeSerialPortWrite(Topic, serial, ToBytes, onError),
            (SerialWriteKind.Bytes, BridgeClientKind.AsynchronousStandard) => client.AsynchronousRaw.SubscribeSerialPortWrite(Topic, serial, ToBytes, onError),
            (SerialWriteKind.Bytes, _) => client.AsynchronousResilient.SubscribeSerialPortWrite(Topic, serial, ToBytes, onError),
            (_, BridgeClientKind.Standard) => client.Raw.SubscribeSerialPortWriteBytes(Topic, serial, onError),
            (_, BridgeClientKind.Resilient) => client.Resilient.SubscribeSerialPortWriteBytes(Topic, serial, onError),
            (_, BridgeClientKind.AsynchronousStandard) => client.AsynchronousRaw.SubscribeSerialPortWriteBytes(Topic, serial, onError),
            _ => client.AsynchronousResilient.SubscribeSerialPortWriteBytes(Topic, serial, onError),
        };
}
