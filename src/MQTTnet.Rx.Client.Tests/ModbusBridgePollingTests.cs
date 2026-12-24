// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
using IoT.Driver.ModbusRx.Reactive.Device;
using MQTTnet.Rx.Modbus.Reactive;
#else
using IoT.Driver.ModbusRx.Device;
using MQTTnet.Rx.Modbus;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
#if REACTIVE_SHIM
using ModbusCreate = MQTTnet.Rx.Modbus.Reactive.Create;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using ModbusCreate = MQTTnet.Rx.Modbus.Create;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that Modbus publishers keep polling through faults and lost connections.</summary>
public sealed class ModbusBridgePollingTests
{
    /// <summary>The MQTT topic used by the publishers.</summary>
    private const string Topic = "modbus/polling";

    /// <summary>Selects the input-register publisher.</summary>
    private const string InputRegisters = "input-registers";

    /// <summary>Selects the holding-register publisher.</summary>
    private const string HoldingRegisters = "holding-registers";

    /// <summary>Selects the discrete-input publisher.</summary>
    private const string Inputs = "inputs";

    /// <summary>Selects the coil publisher.</summary>
    private const string Coils = "coils";

    /// <summary>The polling interval in milliseconds.</summary>
    private const double Interval = 1.0;

    /// <summary>The number of points read by each poll.</summary>
    private const ushort PointCount = 2;

    /// <summary>The number of messages that proves continued publishing.</summary>
    private const int MessageCount = 3;

    /// <summary>The number of queued faults, enough to exhaust the retries of the driver transport twice.</summary>
    private const int FaultCount = 8;

    /// <summary>The longest wait for an expected event.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a factory-created master stays open while publishing and is disposed afterwards.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FromFactory_KeepsMasterUntilUnsubscribedAsync()
    {
        using var simulator = new ModbusSimulator();
        using var mqttClient = new MockMqttClient();
        var masters = new ValueRecorder<ModbusIpMaster>();
        var results = new ValueRecorder<MqttClientPublishResult>();
        var modbus = ModbusCreate.FromFactory(() =>
        {
            var master = simulator.CreateMaster();
            masters.Add(master);
            return master;
        });

        using (Publish(mqttClient, modbus, HoldingRegisters).Subscribe(results.Add))
        {
            _ = await results.WaitForCountAsync(MessageCount, Timeout);
            await Assert.That(masters.Values.Count).IsEqualTo(1);
            await Assert.That(masters.Values[0].IsDisposed).IsFalse();
        }

        await Assert.That(masters.Values[0].IsDisposed).IsTrue();
        await Assert.That(mqttClient.PublishedMessages[0].ConvertPayloadToString()).IsEqualTo("[0,0]");
    }

    /// <summary>Verifies that a serial master sequence keeps its factory-created master open.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task FromSerialFactory_KeepsMasterUntilUnsubscribedAsync()
    {
        var master = Substitute.For<IModbusSerialMaster>();
        var masters = new ValueRecorder<IModbusSerialMaster?>();
        var completed = false;

        using (ModbusCreate.FromSerialFactory(() => master).Subscribe(
            state => masters.Add(state.Master),
            static _ => { },
            () => completed = true))
        {
            await Assert.That(masters.Values.Count).IsEqualTo(1);
            master.DidNotReceive().Dispose();
            await Assert.That(completed).IsFalse();
        }

        master.Received(1).Dispose();
    }

    /// <summary>Verifies that read faults neither dispose a caller-owned master nor stop publishing.</summary>
    /// <param name="fault">The simulated fault.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(ModbusSimulatorFaultKind.IOException)]
    [Arguments(ModbusSimulatorFaultKind.Timeout)]
    [Arguments(ModbusSimulatorFaultKind.CorruptTransactionId)]
    public async Task FromMaster_ResumesAfterReadFaultsAsync(ModbusSimulatorFaultKind fault)
    {
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        using var mqttClient = new MockMqttClient();
        var results = new ValueRecorder<MqttClientPublishResult>();
        using var subscription = Publish(mqttClient, ModbusCreate.FromMaster(master), HoldingRegisters).Subscribe(results.Add);
        var published = await results.WaitForCountAsync(MessageCount, Timeout);

        for (var i = 0; i < FaultCount; i++)
        {
            simulator.QueueFault(fault);
        }

        _ = await results.WaitForCountAsync(published.Count + FaultCount + MessageCount, Timeout);

        await Assert.That(master.IsDisposed).IsFalse();
    }

    /// <summary>Verifies that nothing is published while no master is connected.</summary>
    /// <param name="kind">The publisher to test.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(InputRegisters)]
    [Arguments(HoldingRegisters)]
    [Arguments(Inputs)]
    [Arguments(Coils)]
    public async Task Publishers_PublishNothingWhileDisconnectedAsync(string kind)
    {
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        using var mqttClient = new MockMqttClient();
        using var modbus = new TestSignal<(bool Connected, Exception? Error, ModbusIpMaster? Master)>();
        var results = new ValueRecorder<MqttClientPublishResult>();

        using (Publish(mqttClient, modbus, kind).Subscribe(results.Add))
        {
            modbus.OnNext((false, new InvalidOperationException("not connected"), null));
            modbus.OnNext((true, null, master));
            _ = await results.WaitForCountAsync(MessageCount, Timeout);
        }

        await Assert.That(mqttClient.PublishedMessages[0].ConvertPayloadToString()).IsNotEqualTo("null");
    }

    /// <summary>Verifies that a resilient client enqueues nothing while no master is connected.</summary>
    /// <param name="kind">The publisher to test.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(InputRegisters)]
    [Arguments(HoldingRegisters)]
    [Arguments(Inputs)]
    [Arguments(Coils)]
    public async Task ResilientPublishers_EnqueueNothingWhileDisconnectedAsync(string kind)
    {
        using var simulator = new ModbusSimulator();
        using var master = simulator.CreateMaster();
        using var mqttClient = Substitute.For<IResilientMqttClient>();
        using var modbus = new TestSignal<(bool Connected, Exception? Error, ModbusIpMaster? Master)>();
        using var processed = new TestSignal<ApplicationMessageProcessedEventArgs>();
        var payloads = new ValueRecorder<string>();
        _ = mqttClient.ApplicationMessageProcessed.Returns(processed);
        _ = mqttClient.EnqueueAsync(Arg.Any<MqttApplicationMessage>()).Returns(call =>
        {
            payloads.Add(call.Arg<MqttApplicationMessage>().ConvertPayloadToString());
            return Task.CompletedTask;
        });
        using var subscription = PublishResilient(mqttClient, modbus, kind).Subscribe(static _ => { });

        modbus.OnNext((false, new InvalidOperationException("not connected"), null));
        modbus.OnNext((true, null, master));

        var recorded = await payloads.WaitForCountAsync(1, Timeout);
        await Assert.That(recorded[0]).IsNotEqualTo("null");
    }

    /// <summary>Starts one kind of publisher through a standard client.</summary>
    /// <param name="mqttClient">The MQTT client.</param>
    /// <param name="modbus">The Modbus master sequence.</param>
    /// <param name="kind">The publisher to start.</param>
    /// <returns>The publish results.</returns>
    private static IObservable<MqttClientPublishResult> Publish(
        IMqttClient mqttClient,
        IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus,
        string kind)
    {
        var clients = Signal.Emit(mqttClient);
        return kind switch
        {
            InputRegisters => clients.PublishInputRegisters(modbus, Topic, 0, PointCount, Interval),
            HoldingRegisters => clients.PublishHoldingRegisters(modbus, Topic, 0, PointCount, Interval),
            Inputs => clients.PublishInputs(modbus, Topic, 0, PointCount, Interval),
            _ => clients.PublishCoils(modbus, Topic, 0, PointCount, Interval),
        };
    }

    /// <summary>Starts one kind of publisher through a resilient client.</summary>
    /// <param name="mqttClient">The MQTT client.</param>
    /// <param name="modbus">The Modbus master sequence.</param>
    /// <param name="kind">The publisher to start.</param>
    /// <returns>The processed messages.</returns>
    private static IObservable<ApplicationMessageProcessedEventArgs> PublishResilient(
        IResilientMqttClient mqttClient,
        IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus,
        string kind)
    {
        var clients = Signal.Emit(mqttClient);
        return kind switch
        {
            InputRegisters => clients.PublishInputRegisters(modbus, Topic, 0, PointCount, Interval),
            HoldingRegisters => clients.PublishHoldingRegisters(modbus, Topic, 0, PointCount, Interval),
            Inputs => clients.PublishInputs(modbus, Topic, 0, PointCount, Interval),
            _ => clients.PublishCoils(modbus, Topic, 0, PointCount, Interval),
        };
    }
}
