// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Reports a connection that the broker refused.</summary>
[System.Diagnostics.DebuggerDisplay("MqttClientConnectRejectedException: {Message}")]
public sealed class MqttClientConnectRejectedException : MqttCommunicationException
{
    /// <summary>Initializes a new instance of the <see cref="MqttClientConnectRejectedException"/> class.</summary>
    public MqttClientConnectRejectedException()
        : base("The broker refused the connection.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttClientConnectRejectedException"/> class.</summary>
    /// <param name="message">The exception message.</param>
    public MqttClientConnectRejectedException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttClientConnectRejectedException"/> class.</summary>
    /// <param name="message">The exception message.</param>
    /// <param name="innerException">The cause of the refusal.</param>
    public MqttClientConnectRejectedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttClientConnectRejectedException"/> class.</summary>
    /// <param name="connectResult">The refusal returned by the broker.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connectResult"/> is <see langword="null"/>.</exception>
    public MqttClientConnectRejectedException(MqttClientConnectResult connectResult)
        : base(CreateMessage(connectResult)) => ConnectResult = connectResult;

    /// <summary>Gets the refusal returned by the broker, when one is available.</summary>
    public MqttClientConnectResult? ConnectResult { get; }

    /// <summary>Describes the refusal.</summary>
    /// <param name="connectResult">The refusal returned by the broker.</param>
    /// <returns>The exception message.</returns>
    private static string CreateMessage(MqttClientConnectResult connectResult)
    {
        ArgumentNullException.ThrowIfNull(connectResult);
        return string.IsNullOrEmpty(connectResult.ReasonString)
            ? $"The broker refused the connection: {connectResult.ResultCode}."
            : $"The broker refused the connection: {connectResult.ResultCode} ({connectResult.ReasonString}).";
    }
}
