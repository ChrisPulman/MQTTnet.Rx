// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Writes MQTT payloads through the current master of a Modbus sequence.</summary>
/// <typeparam name="T">The parsed value type.</typeparam>
/// <param name="modbus">The master sequence.</param>
/// <param name="topic">The MQTT topic that carries the payloads.</param>
/// <param name="parse">Parses one MQTT payload.</param>
internal sealed class ModbusPayloadWriter<T>(
    IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus,
    string topic,
    Func<string, T> parse) : IDisposable
{
    /// <summary>Protects the connection lifetime.</summary>
    private readonly Lock _gate = new();

    /// <summary>Provides the current master.</summary>
    private ModbusMasterConnection<ModbusIpMaster> _connection = new(modbus, null);

    /// <summary>Stores whether this writer has been disposed.</summary>
    private bool _disposed;

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
        }

        _connection.Dispose();
    }

    /// <summary>Writes one payload synchronously.</summary>
    /// <param name="payload">The MQTT payload.</param>
    /// <param name="writer">Writes the parsed value.</param>
    internal void Write(string payload, Action<ModbusIpMaster, T> writer)
    {
        var master = GetMaster();
        var value = parse(payload);
        try
        {
            writer(master, value);
        }
        catch
        {
            Reconnect();
            throw;
        }
    }

    /// <summary>Writes one payload asynchronously.</summary>
    /// <param name="payload">The MQTT payload.</param>
    /// <param name="writerAsync">Writes the parsed value.</param>
    /// <returns>A task that completes when the value is written.</returns>
    internal async Task WriteAsync(string payload, Func<ModbusIpMaster, T, Task> writerAsync)
    {
        var master = GetMaster();
        var value = parse(payload);
        try
        {
            await writerAsync(master, value).ConfigureAwait(false);
        }
        catch
        {
            Reconnect();
            throw;
        }
    }

    /// <summary>Gets the connected master, after subscribing again when the master sequence has failed.</summary>
    /// <returns>The connected master.</returns>
    /// <exception cref="InvalidOperationException">No master is connected.</exception>
    private ModbusIpMaster GetMaster()
    {
        if (_connection.Error is not null)
        {
            Reconnect();
        }

        return _connection.Current ?? throw new InvalidOperationException(
            $"The message on topic '{topic}' was not written because no Modbus master is connected.",
            _connection.Error);
    }

    /// <summary>Subscribes to the master sequence again, so that a sequence can replace a master it owns.</summary>
    private void Reconnect()
    {
        var master = _connection.Current;
        _connection.Dispose();
        ModbusMasterConnection<ModbusIpMaster> connection = new(modbus, master);
        lock (_gate)
        {
            _connection = connection;
            if (!_disposed)
            {
                return;
            }
        }

        connection.Dispose();
    }
}
