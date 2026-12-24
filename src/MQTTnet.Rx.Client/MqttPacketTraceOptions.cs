// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Formatter;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Configures how inspected MQTT packets are decoded.</summary>
[System.Diagnostics.DebuggerDisplay("MqttPacketTraceOptions: {ProtocolVersion}")]
public sealed record MqttPacketTraceOptions
{
    /// <summary>Gets the options that decode MQTT 5 packets with the system clock and without redaction.</summary>
    public static MqttPacketTraceOptions Default { get; } = new();

    /// <summary>Gets the protocol version assumed until a CONNECT packet announces the version.</summary>
    /// <exception cref="ArgumentException">The version is <see cref="MqttProtocolVersion.Unknown"/>.</exception>
    public MqttProtocolVersion ProtocolVersion
    {
        get;
        init
        {
            if (value == MqttProtocolVersion.Unknown)
            {
                throw new ArgumentException("A specific MQTT protocol version is required.", nameof(value));
            }

            field = value;
        }
    } = MqttProtocolVersion.V500;

    /// <summary>
    /// Gets a value indicating whether user names, passwords and authentication data are removed from the decoded
    /// packet and its raw bytes. Text descriptions hide them in either case.
    /// </summary>
    public bool RedactCredentials { get; init; }

    /// <summary>Gets the clock that supplies packet timestamps.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
