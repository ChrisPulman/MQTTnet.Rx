// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
#if REACTIVE_SHIM
using IoT.Driver.ABPlcRx.Reactive;
using IoT.Driver.S7PlcRx.Reactive;
using IoT.Driver.Serial.Reactive;
using MQTTnet.Rx.ABPlc.Reactive;
using MQTTnet.Rx.Modbus.Reactive;
using MQTTnet.Rx.S7Plc.Reactive;
using MQTTnet.Rx.SerialPort.Reactive;
#else
using IoT.Driver.ABPlcRx;
using IoT.Driver.S7PlcRx;
using IoT.Driver.Serial;
using MQTTnet.Rx.ABPlc;
using MQTTnet.Rx.Modbus;
using MQTTnet.Rx.S7Plc;
using MQTTnet.Rx.SerialPort;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using ModbusReaderState = (bool Connected, System.Exception? Error, object? Data);

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that a device value that cannot be formatted does not cost the values that follow it.</summary>
public sealed class BridgeFormatterFailureTests
{
    /// <summary>The topic of every message.</summary>
    private const string Topic = "bridge/values";

    /// <summary>The name of every device value.</summary>
    private const string Variable = "Speed";

    /// <summary>The value that the formatter rejects.</summary>
    private const byte Rejected = 0;

    /// <summary>The device values. The last ones arrive immediately after several failures.</summary>
    private static readonly byte[] Values = [1, Rejected, 2, Rejected, 3, Rejected, 4];

    /// <summary>The payloads of the values that the formatter accepts.</summary>
    private static readonly string[] Payloads = ["1", "2", "3", "4"];

    /// <summary>Verifies the values of an Allen-Bradley bulk bridge.</summary>
    /// <param name="resilient">Whether the resilient client publishes.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ABPlcTags_KeepTheValuesAfterAFailureAsync(bool resilient)
    {
        using var values = new TestSignal<IReadOnlyDictionary<string, object?>>();
        var plc = Substitute.For<IABPlcRx>();
        _ = plc.ObserveMany(Variable).Returns(values);

        await AssertPayloadsAsync(
            resilient,
            client => client.PublishABPlcTags(Topic, plc, static batch => Format((byte)batch[Variable]!), Variable),
            client => client.PublishABPlcTags(Topic, plc, static batch => Format((byte)batch[Variable]!), Variable),
            value => values.OnNext(new Dictionary<string, object?> { [Variable] = value }));
    }

    /// <summary>Verifies the values of an S7 batch bridge.</summary>
    /// <param name="resilient">Whether the resilient client publishes.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task S7PlcTags_KeepTheValuesAfterAFailureAsync(bool resilient)
    {
        var tag = new Tag(Variable, "DB1.DBB0", typeof(byte));
        using var values = new TestSignal<Tag?>();
        using var plc = Substitute.For<IRxS7>();
        _ = plc.TagList.Returns([tag]);
        _ = plc.ObserveAll.Returns(values);

        await AssertPayloadsAsync(
            resilient,
            client => client.PublishS7PlcTags(Topic, plc, Rejected, static batch => Format(batch[Variable]), Variable),
            client => client.PublishS7PlcTags(Topic, plc, Rejected, static batch => Format(batch[Variable]), Variable),
            value =>
            {
                tag.Value = value;
                values.OnNext(tag);
            });
    }

    /// <summary>Verifies the received bytes of a serial port bridge.</summary>
    /// <param name="resilient">Whether the resilient client publishes.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SerialPortBytes_KeepTheValuesAfterAFailureAsync(bool resilient)
    {
        using var values = new TestSignal<byte>();
        var serialPort = Substitute.For<ISerialPortRx>();
        _ = serialPort.DataReceivedBytes.Returns(values);

        await AssertPayloadsAsync(
            resilient,
            client => client.PublishSerialPortBytes(Topic, serialPort, Format),
            client => client.PublishSerialPortBytes(Topic, serialPort, Format),
            values.OnNext);
    }

    /// <summary>Verifies the reader states of a Modbus bridge.</summary>
    /// <param name="resilient">Whether the resilient client publishes.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ModbusStates_KeepTheValuesAfterAFailureAsync(bool resilient)
    {
        using var values = new TestSignal<ModbusReaderState>();

        await AssertPayloadsAsync(
            resilient,
            client => client.PublishModbus(values, Topic, static data => Format((byte)data)),
            client => client.PublishModbus(values, Topic, static data => Format((byte)data)),
            value => values.OnNext((true, null, value)));
    }

    /// <summary>Publishes the device values and verifies the payloads.</summary>
    /// <param name="resilient">Whether the resilient client publishes.</param>
    /// <param name="publish">Starts the bridge on a standard client.</param>
    /// <param name="publishResilient">Starts the bridge on a resilient client.</param>
    /// <param name="emit">Emits one device value.</param>
    /// <returns>A task that represents the asynchronous assertion.</returns>
    private static async Task AssertPayloadsAsync(
        bool resilient,
        Func<IObservable<IMqttClient>, IObservable<MqttClientPublishResult>> publish,
        Func<IObservable<IResilientMqttClient>, IObservable<ApplicationMessageProcessedEventArgs>> publishResilient,
        Action<byte> emit)
    {
        var payloads = await BridgePayload.PublishManyAsync(
            resilient,
            publish,
            publishResilient,
            () => Array.ForEach(Values, emit),
            Payloads.Length);

        await Assert.That(payloads).IsEquivalentTo(Payloads, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    /// <summary>Formats a device value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The invariant text.</returns>
    /// <exception cref="FormatException">The value is rejected.</exception>
    private static string Format(byte value) =>
        value == Rejected ? throw new FormatException("The value is rejected.") : value.ToString(CultureInfo.InvariantCulture);
}
