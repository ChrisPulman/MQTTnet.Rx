// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
using ModbusMasterState = (bool Connected, System.Exception? Error, IoT.Driver.ModbusRx.Reactive.Device.ModbusIpMaster? Master);
#else
using ModbusMasterState = (bool Connected, System.Exception? Error, IoT.Driver.ModbusRx.Device.ModbusIpMaster? Master);
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Provides reactive MQTT extensions for Modbus reads and writes.</summary>
public static partial class CreateExtensions
{
    /// <summary>Extends a resilient MQTT client sequence with Modbus subscriptions.</summary>
    /// <param name="client">The resilient MQTT client sequence.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Subscribes to MQTT messages and writes parsed values synchronously.</summary>
        /// <typeparam name="T">The parsed value type.</typeparam>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="parse">Parses the MQTT payload.</param>
        /// <param name="writer">Writes a value through the current Modbus master.</param>
        /// <returns>A disposable that ends both subscriptions.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeWrite<T>(
            IObservable<ModbusMasterState> modbus,
            string topic,
            Func<string, T> parse,
            Action<ModbusIpMaster, T> writer) =>
            client.SubscribeWrite(modbus, topic, parse, writer, null);

        /// <summary>Subscribes to MQTT messages, writes parsed values synchronously and reports failures.</summary>
        /// <typeparam name="T">The parsed value type.</typeparam>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="parse">Parses the MQTT payload.</param>
        /// <param name="writer">Writes a value through the current Modbus master.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends both subscriptions.</returns>
        public IDisposable SubscribeWrite<T>(
            IObservable<ModbusMasterState> modbus,
            string topic,
            Func<string, T> parse,
            Action<ModbusIpMaster, T> writer,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(modbus);
            ArgumentNullException.ThrowIfNull(parse);
            ArgumentNullException.ThrowIfNull(writer);
            return WritePayloads(
                client.SubscribeToNewMessages(topic),
                new(modbus, topic, parse),
                writer,
                onError);
        }

        /// <summary>Subscribes to MQTT messages and writes parsed values asynchronously in arrival order.</summary>
        /// <typeparam name="T">The parsed value type.</typeparam>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="parse">Parses the MQTT payload.</param>
        /// <param name="writerAsync">Writes a value asynchronously through the current Modbus master.</param>
        /// <returns>A disposable that ends both subscriptions.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeWrite<T>(
            IObservable<ModbusMasterState> modbus,
            string topic,
            Func<string, T> parse,
            Func<ModbusIpMaster, T, Task> writerAsync) =>
            client.SubscribeWrite(modbus, topic, parse, writerAsync, null);

        /// <summary>Subscribes to MQTT messages, writes parsed values asynchronously in arrival order and reports failures.</summary>
        /// <typeparam name="T">The parsed value type.</typeparam>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="parse">Parses the MQTT payload.</param>
        /// <param name="writerAsync">Writes a value asynchronously through the current Modbus master.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends both subscriptions.</returns>
        public IDisposable SubscribeWrite<T>(
            IObservable<ModbusMasterState> modbus,
            string topic,
            Func<string, T> parse,
            Func<ModbusIpMaster, T, Task> writerAsync,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(modbus);
            ArgumentNullException.ThrowIfNull(parse);
            ArgumentNullException.ThrowIfNull(writerAsync);
            return WritePayloadsInOrder(
                client.SubscribeToNewMessages(topic),
                new(modbus, topic, parse),
                writerAsync,
                onError);
        }

        /// <summary>Subscribes to a single-register write topic.</summary>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="address">The register address.</param>
        /// <param name="writer">Writes the address and parsed register value.</param>
        /// <returns>A disposable that ends the subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeWriteSingleRegister(
            IObservable<ModbusMasterState> modbus,
            string topic,
            ushort address,
            Action<ModbusIpMaster, ushort, ushort> writer) =>
            client.SubscribeWriteSingleRegister(modbus, topic, address, writer, null);

        /// <summary>Subscribes to a single-register write topic and reports failures.</summary>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="address">The register address.</param>
        /// <param name="writer">Writes the address and parsed register value.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the subscription.</returns>
        public IDisposable SubscribeWriteSingleRegister(
            IObservable<ModbusMasterState> modbus,
            string topic,
            ushort address,
            Action<ModbusIpMaster, ushort, ushort> writer,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(writer);
            return client.SubscribeWrite(modbus, topic, RegisterParser, (master, value) => writer(master, address, value), onError);
        }

        /// <summary>Subscribes to a multiple-register write topic.</summary>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="startAddress">The first register address.</param>
        /// <param name="writer">Writes the starting address and parsed register values.</param>
        /// <returns>A disposable that ends the subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeWriteMultipleRegisters(
            IObservable<ModbusMasterState> modbus,
            string topic,
            ushort startAddress,
            Action<ModbusIpMaster, ushort, ushort[]> writer) =>
            client.SubscribeWriteMultipleRegisters(modbus, topic, startAddress, writer, null);

        /// <summary>Subscribes to a multiple-register write topic and reports failures.</summary>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="startAddress">The first register address.</param>
        /// <param name="writer">Writes the starting address and parsed register values.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the subscription.</returns>
        public IDisposable SubscribeWriteMultipleRegisters(
            IObservable<ModbusMasterState> modbus,
            string topic,
            ushort startAddress,
            Action<ModbusIpMaster, ushort, ushort[]> writer,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(writer);
            return client.SubscribeWrite(modbus, topic, RegistersParser, (master, values) => writer(master, startAddress, values), onError);
        }

        /// <summary>Subscribes to a single-coil write topic.</summary>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="address">The coil address.</param>
        /// <param name="writer">Writes the address and parsed coil value.</param>
        /// <returns>A disposable that ends the subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeWriteSingleCoil(
            IObservable<ModbusMasterState> modbus,
            string topic,
            ushort address,
            Action<ModbusIpMaster, ushort, bool> writer) =>
            client.SubscribeWriteSingleCoil(modbus, topic, address, writer, null);

        /// <summary>Subscribes to a single-coil write topic and reports failures.</summary>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="address">The coil address.</param>
        /// <param name="writer">Writes the address and parsed coil value.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the subscription.</returns>
        public IDisposable SubscribeWriteSingleCoil(
            IObservable<ModbusMasterState> modbus,
            string topic,
            ushort address,
            Action<ModbusIpMaster, ushort, bool> writer,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(writer);
            return client.SubscribeWrite(modbus, topic, CoilParser, (master, value) => writer(master, address, value), onError);
        }

        /// <summary>Subscribes to a multiple-coil write topic.</summary>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="startAddress">The first coil address.</param>
        /// <param name="writer">Writes the starting address and parsed coil values.</param>
        /// <returns>A disposable that ends the subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IDisposable SubscribeWriteMultipleCoils(
            IObservable<ModbusMasterState> modbus,
            string topic,
            ushort startAddress,
            Action<ModbusIpMaster, ushort, bool[]> writer) =>
            client.SubscribeWriteMultipleCoils(modbus, topic, startAddress, writer, null);

        /// <summary>Subscribes to a multiple-coil write topic and reports failures.</summary>
        /// <param name="modbus">The Modbus master state sequence.</param>
        /// <param name="topic">The MQTT topic.</param>
        /// <param name="startAddress">The first coil address.</param>
        /// <param name="writer">Writes the starting address and parsed coil values.</param>
        /// <param name="onError">Receives each failure, or <see langword="null"/> to trace it. Later messages are still written.</param>
        /// <returns>A disposable that ends the subscription.</returns>
        public IDisposable SubscribeWriteMultipleCoils(
            IObservable<ModbusMasterState> modbus,
            string topic,
            ushort startAddress,
            Action<ModbusIpMaster, ushort, bool[]> writer,
            Action<Exception>? onError)
        {
            ArgumentNullException.ThrowIfNull(writer);
            return client.SubscribeWrite(modbus, topic, CoilsParser, (master, values) => writer(master, startAddress, values), onError);
        }
    }
}
