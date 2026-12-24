// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using IoT.Driver.Core;
#if REACTIVE_SHIM
using IoT.Driver.ABPlcRx.Reactive;
using IoT.Driver.MitsubishiRx.Reactive;
using IoT.Driver.ModbusRx.Reactive.Device;
using IoT.Driver.OmronPlcRx.Reactive;
using IoT.Driver.OmronPlcRx.Reactive.Tags;
using IoT.Driver.S7PlcRx.Reactive;
using IoT.Driver.S7PlcRx.Reactive.LogicalTags;
using IoT.Driver.Serial.Reactive;
using MQTTnet.Rx.ABPlc.Reactive;
using MQTTnet.Rx.Mitsubishi.Reactive;
using MQTTnet.Rx.Modbus.Reactive;
using MQTTnet.Rx.OmronPlc.Reactive;
using MQTTnet.Rx.S7Plc.Reactive;
using MQTTnet.Rx.SerialPort.Reactive;
using MitsubishiClient = IoT.Driver.MitsubishiRx.Reactive.MitsubishiRx;
using ModbusCreate = MQTTnet.Rx.Modbus.Reactive.Create;
#else
using IoT.Driver.ABPlcRx;
using IoT.Driver.MitsubishiRx;
using IoT.Driver.ModbusRx.Device;
using IoT.Driver.OmronPlcRx;
using IoT.Driver.OmronPlcRx.Tags;
using IoT.Driver.S7PlcRx;
using IoT.Driver.S7PlcRx.LogicalTags;
using IoT.Driver.Serial;
using MQTTnet.Rx.ABPlc;
using MQTTnet.Rx.Mitsubishi;
using MQTTnet.Rx.Modbus;
using MQTTnet.Rx.OmronPlc;
using MQTTnet.Rx.S7Plc;
using MQTTnet.Rx.SerialPort;
using MitsubishiClient = IoT.Driver.MitsubishiRx.MitsubishiRx;
using ModbusCreate = MQTTnet.Rx.Modbus.Create;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that a write bridge never writes a message that arrived before the bridge started.</summary>
public sealed class BridgeOldMessageTests
{
    /// <summary>The topic of the bridges.</summary>
    private const string Topic = OldMessageScenario.Topic;

    /// <summary>The port stored in the options of the Mitsubishi simulator.</summary>
    private const int SimulatorPort = 49_998;

    /// <summary>The tag that the bridges write.</summary>
    private static readonly LogicalTagKey<int> Tag = new("OldMessages.Value");

    /// <summary>Verifies the Allen-Bradley bridges.</summary>
    /// <param name="bridge">The write method.</param>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task AllenBradley_WritesOnlyNewMessagesAsync(
        [Matrix("SubscribeABPlcTag", "SubscribeABPlcTags", "SubscribeABLogicalTags")] string bridge,
        [Matrix] bool resilient)
    {
        using var plc = new ABPlcSimulator();
        using var tags = plc.CreateLogicalTagClient();
        await OldMessageScenario.AssertAsync(resilient, (client, scenario) => (bridge, resilient) switch
        {
            ("SubscribeABPlcTag", false) => client.Raw.SubscribeABPlcTag(Topic, Tag.Name, plc, scenario.Parse<int>, Ignore),
            ("SubscribeABPlcTag", true) => client.Resilient.SubscribeABPlcTag(Topic, Tag.Name, plc, scenario.Parse<int>, Ignore),
            ("SubscribeABPlcTags", false) => client.Raw.SubscribeABPlcTags(Topic, plc, scenario.Parse<IReadOnlyDictionary<string, object?>>, Ignore),
            ("SubscribeABPlcTags", true) => client.Resilient.SubscribeABPlcTags(Topic, plc, scenario.Parse<IReadOnlyDictionary<string, object?>>, Ignore),
            (_, false) => client.Raw.SubscribeABLogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore),
            _ => client.Resilient.SubscribeABLogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore),
        });
    }

    /// <summary>Verifies the S7 bridges, including the overloads without an error callback.</summary>
    /// <param name="bridge">The write method.</param>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <param name="useCallback">Whether to use the overload with an error callback.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task S7_WritesOnlyNewMessagesAsync(
        [Matrix("SubscribeS7PlcTag", "SubscribeS7PlcTags", "SubscribeS7LogicalTags")] string bridge,
        [Matrix] bool resilient,
        [Matrix] bool useCallback)
    {
        using var plc = Substitute.For<IRxS7>();
        using var tags = new S7LogicalTagClient(plc, new LogicalTagCatalog(), TimeProvider.System);
        await OldMessageScenario.AssertAsync(resilient, (client, scenario) => (bridge, resilient, useCallback) switch
        {
            ("SubscribeS7PlcTag", false, false) => client.Raw.SubscribeS7PlcTag(Topic, Tag, plc, scenario.Parse<int>),
            ("SubscribeS7PlcTag", false, true) => client.Raw.SubscribeS7PlcTag(Topic, Tag, plc, scenario.Parse<int>, Ignore),
            ("SubscribeS7PlcTag", true, false) => client.Resilient.SubscribeS7PlcTag(Topic, Tag, plc, scenario.Parse<int>),
            ("SubscribeS7PlcTag", true, true) => client.Resilient.SubscribeS7PlcTag(Topic, Tag, plc, scenario.Parse<int>, Ignore),
            ("SubscribeS7PlcTags", false, false) =>
                client.Raw.SubscribeS7PlcTags(Topic, plc, scenario.Parse<IReadOnlyDictionary<string, int>>, CancellationToken.None),
            ("SubscribeS7PlcTags", false, true) =>
                client.Raw.SubscribeS7PlcTags(Topic, plc, scenario.Parse<IReadOnlyDictionary<string, int>>, Ignore, CancellationToken.None),
            ("SubscribeS7PlcTags", true, false) =>
                client.Resilient.SubscribeS7PlcTags(Topic, plc, scenario.Parse<IReadOnlyDictionary<string, int>>, CancellationToken.None),
            ("SubscribeS7PlcTags", true, true) =>
                client.Resilient.SubscribeS7PlcTags(Topic, plc, scenario.Parse<IReadOnlyDictionary<string, int>>, Ignore, CancellationToken.None),
            (_, false, false) =>
                client.Raw.SubscribeS7LogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, CancellationToken.None),
            (_, false, true) =>
                client.Raw.SubscribeS7LogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore, CancellationToken.None),
            (_, true, false) =>
                client.Resilient.SubscribeS7LogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, CancellationToken.None),
            _ => client.Resilient.SubscribeS7LogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore, CancellationToken.None),
        });
    }

    /// <summary>Verifies the Mitsubishi bridges.</summary>
    /// <param name="bulk">Whether to write several tags.</param>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task Mitsubishi_WritesOnlyNewMessagesAsync([Matrix] bool bulk, [Matrix] bool resilient)
    {
        var options = new MitsubishiClientOptions(
            "127.0.0.1",
            SimulatorPort,
            MitsubishiFrameType.ThreeE,
            CommunicationDataCode.Binary,
            MitsubishiTransportKind.Tcp);
        await using var transport = new MitsubishiSimulatorTransport(new MitsubishiSimulatorMemory());
        await using var owner = new MitsubishiClient(options, transport, scheduler: null);
        using var tags = owner.CreateLogicalTagClient(null, TimeSpan.FromSeconds(1), null);
        await OldMessageScenario.AssertAsync(resilient, (client, scenario) => (bulk, resilient) switch
        {
            (false, false) => client.Raw.SubscribeMitsubishiTag(Topic, Tag, tags, scenario.Parse<int>, Ignore, CancellationToken.None),
            (false, true) => client.Resilient.SubscribeMitsubishiTag(Topic, Tag, tags, scenario.Parse<int>, Ignore, CancellationToken.None),
            (true, false) =>
                client.Raw.SubscribeMitsubishiTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore, CancellationToken.None),
            _ => client.Resilient.SubscribeMitsubishiTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore, CancellationToken.None),
        });
    }

    /// <summary>Verifies the Omron bridges, including the overload without an error callback.</summary>
    /// <param name="bridge">The write method.</param>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task Omron_WritesOnlyNewMessagesAsync(
        [Matrix("SubscribeOmronPlcTag", "SubscribeOmronPlcTagOrdered", "SubscribeOmronLogicalTags", "WithoutCallback")] string bridge,
        [Matrix] bool resilient)
    {
        using var plc = new OmronPlcSimulator();
        using var tags = new OmronLogicalTagClient(plc);
        await OldMessageScenario.AssertAsync(resilient, (client, scenario) => (bridge, resilient) switch
        {
            ("SubscribeOmronPlcTag", false) => client.Raw.SubscribeOmronPlcTag(Topic, Tag, plc, scenario.Parse<int>, Ignore),
            ("SubscribeOmronPlcTag", true) => client.Resilient.SubscribeOmronPlcTag(Topic, Tag, plc, scenario.Parse<int>, Ignore),
            ("SubscribeOmronPlcTagOrdered", false) =>
                client.Raw.SubscribeOmronPlcTagOrdered(Topic, Tag, plc, scenario.Parse<int>, Ignore, CancellationToken.None),
            ("SubscribeOmronPlcTagOrdered", true) =>
                client.Resilient.SubscribeOmronPlcTagOrdered(Topic, Tag, plc, scenario.Parse<int>, Ignore, CancellationToken.None),
            ("SubscribeOmronLogicalTags", false) =>
                client.Raw.SubscribeOmronLogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore, CancellationToken.None),
            ("SubscribeOmronLogicalTags", true) =>
                client.Resilient.SubscribeOmronLogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore, CancellationToken.None),
            (_, false) => client.Raw.SubscribeOmronLogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, CancellationToken.None),
            _ => client.Resilient.SubscribeOmronLogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, CancellationToken.None),
        });
    }

    /// <summary>Verifies the Modbus bridges.</summary>
    /// <param name="asynchronous">Whether to use an asynchronous writer.</param>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task Modbus_WritesOnlyNewMessagesAsync([Matrix] bool asynchronous, [Matrix] bool resilient)
    {
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        var modbus = ModbusCreate.FromMaster(master);
        Action<ModbusIpMaster, int> write = static (_, _) => { };
        Func<ModbusIpMaster, int, Task> writeAsync = static (_, _) => Task.CompletedTask;
        await OldMessageScenario.AssertAsync(resilient, (client, scenario) => (asynchronous, resilient) switch
        {
            (false, false) => client.Raw.SubscribeWrite(modbus, Topic, scenario.Parse<int>, write, Ignore),
            (false, true) => client.Resilient.SubscribeWrite(modbus, Topic, scenario.Parse<int>, write, Ignore),
            (true, false) => client.Raw.SubscribeWrite(modbus, Topic, scenario.Parse<int>, writeAsync, Ignore),
            _ => client.Resilient.SubscribeWrite(modbus, Topic, scenario.Parse<int>, writeAsync, Ignore),
        });
    }

    /// <summary>Verifies the serial-port bridges.</summary>
    /// <param name="kind">The write operation.</param>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task SerialPort_WritesOnlyNewMessagesAsync([Matrix] SerialWriteKind kind, [Matrix] bool resilient)
    {
        using var port = Substitute.For<ISerialPortRx>();
        await OldMessageScenario.AssertAsync(resilient, (client, scenario) =>
        {
            port.When(static value => value.Write(Arg.Any<ReadOnlyMemory<byte>>()))
                .Do(call => scenario.Record(Encoding.UTF8.GetString(call.Arg<ReadOnlyMemory<byte>>().Span)));
            return (kind, resilient) switch
            {
                (SerialWriteKind.Line, false) => client.Raw.SubscribeSerialPortWriteLine(Topic, port, scenario.Parse<string>, Ignore),
                (SerialWriteKind.Line, true) => client.Resilient.SubscribeSerialPortWriteLine(Topic, port, scenario.Parse<string>, Ignore),
                (SerialWriteKind.Text, false) => client.Raw.SubscribeSerialPortWrite(Topic, port, scenario.Parse<string>, Ignore),
                (SerialWriteKind.Text, true) => client.Resilient.SubscribeSerialPortWrite(Topic, port, scenario.Parse<string>, Ignore),
                (SerialWriteKind.Bytes, false) => client.Raw.SubscribeSerialPortWrite(Topic, port, scenario.Parse<byte[]>, Ignore),
                (SerialWriteKind.Bytes, true) => client.Resilient.SubscribeSerialPortWrite(Topic, port, scenario.Parse<byte[]>, Ignore),
                (_, false) => client.Raw.SubscribeSerialPortWriteBytes(Topic, port, Ignore),
                _ => client.Resilient.SubscribeSerialPortWriteBytes(Topic, port, Ignore),
            };
        });
    }

    /// <summary>Ignores the failure that the scenario causes for every payload.</summary>
    /// <param name="error">The failure.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Ignore(Exception error) => _ = error;
}
