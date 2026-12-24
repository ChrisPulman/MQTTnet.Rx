// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Describes a failed connection attempt that a reconnect policy evaluates.</summary>
/// <param name="Attempt">The one-based number of consecutive failed attempts.</param>
/// <param name="Exception">The failure, when the attempt threw.</param>
/// <param name="ResultCode">The code returned by the broker, when it refused the connection.</param>
[System.Diagnostics.DebuggerDisplay("MqttReconnectContext: {Attempt} {ResultCode}")]
public sealed record MqttReconnectContext(int Attempt, Exception? Exception, MqttClientConnectResultCode? ResultCode)
{
    /// <summary>Gets a value indicating whether repeating the attempt with the same options cannot succeed.</summary>
    public bool IsPermanentFailure => ResultCode is
        MqttClientConnectResultCode.MalformedPacket
        or MqttClientConnectResultCode.ProtocolError
        or MqttClientConnectResultCode.UnsupportedProtocolVersion
        or MqttClientConnectResultCode.ClientIdentifierNotValid
        or MqttClientConnectResultCode.BadUserNameOrPassword
        or MqttClientConnectResultCode.NotAuthorized
        or MqttClientConnectResultCode.Banned
        or MqttClientConnectResultCode.BadAuthenticationMethod;
}
