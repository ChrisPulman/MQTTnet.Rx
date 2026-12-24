// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Recognizes devices in messages. Every member can be used from any thread.</summary>
internal sealed class DeviceRegistry
{
    /// <summary>Limits the size of a payload that is examined.</summary>
    private const int MaximumPayloadSize = 1024 * 1024;

    /// <summary>Protects the devices.</summary>
    private readonly Lock _gate = new();

    /// <summary>Reads the messages of Sparkplug B.</summary>
    private readonly SparkplugReader _sparkplug;

    /// <summary>Stores the devices.</summary>
    private readonly DeviceStore _store = new();

    /// <summary>Initializes a new instance of the <see cref="DeviceRegistry"/> class.</summary>
    internal DeviceRegistry() => _sparkplug = new(_store);

    /// <summary>Removes everything.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _store.Clear();
            _sparkplug.Clear();
        }
    }

    /// <summary>Lists the values of a device.</summary>
    /// <param name="key">The key of the device.</param>
    /// <returns>The values, which are empty when the device does not exist.</returns>
    internal List<DeviceEntity> GetEntities(string key)
    {
        lock (_gate)
        {
            return _store.Find(key) is { } device ? [.. device.Entities.Values] : [];
        }
    }

    /// <summary>Examines a message.</summary>
    /// <param name="message">The message.</param>
    /// <returns><see langword="true"/> when a device has changed.</returns>
    internal bool Read(DeviceMessage message)
    {
        if (message.Payload.Length > MaximumPayloadSize)
        {
            return false;
        }

        lock (_gate)
        {
            _store.Apply(message);
            try
            {
                Recognize(message);
            }
            catch (InvalidOperationException)
            {
                // A JSON text with damaged characters is detected only when it is read. The rest of the description stays usable.
            }

            return _store.HasChanges;
        }
    }

    /// <summary>Takes the changes since the last call.</summary>
    /// <returns>The changes.</returns>
    internal DeviceChanges TakeChanges()
    {
        lock (_gate)
        {
            return new(_store.TakeChanges(), _store.Count, _store.DroppedCount);
        }
    }

    /// <summary>Passes a message to the reader of its convention.</summary>
    /// <param name="message">The message.</param>
    private void Recognize(DeviceMessage message)
    {
        switch (message.Levels[0])
        {
            case "homeassistant":
            {
                HomeAssistantReader.Read(message, _store);
                break;
            }

            case "homie":
            {
                HomieReader.Read(message, _store);
                break;
            }

            case "tasmota":
            {
                TasmotaReader.Read(message, _store);
                break;
            }

            case SparkplugReader.Namespace or SparkplugReader.HostLevel:
            {
                _sparkplug.Read(message);
                break;
            }
        }
    }
}
