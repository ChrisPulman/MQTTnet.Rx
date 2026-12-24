// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides data for the event that is raised when an attempt to connect to the MQTT server fails.</summary>
/// <param name="connectResult">The result of the connection attempt, or null if the server was not reachable.</param>
/// <param name="exception">The exception that caused the connection attempt to fail. Cannot be null.</param>
/// <param name="attempt">The number of consecutive failed attempts, or 0 when it is unknown.</param>
/// <param name="retryDelay">The delay before the next attempt, or null when no attempt follows.</param>
[System.Diagnostics.DebuggerDisplay("ConnectingFailedEventArgs: {ConnectResult}")]
public sealed class ConnectingFailedEventArgs(
    MqttClientConnectResult? connectResult,
    Exception exception,
    int attempt,
    TimeSpan? retryDelay) : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="ConnectingFailedEventArgs"/> class without retry details.</summary>
    /// <param name="connectResult">The answer of the server, if any.</param>
    /// <param name="exception">The failure.</param>
    public ConnectingFailedEventArgs(MqttClientConnectResult? connectResult, Exception exception)
        : this(connectResult, exception, 0, null)
    {
    }

    /// <summary>Gets the result of the most recent MQTT client connection attempt, if available.</summary>
    public MqttClientConnectResult? ConnectResult { get; } = connectResult;

    /// <summary>Gets the exception that caused the current operation to fail.</summary>
    public Exception Exception { get; } = exception;

    /// <summary>Gets the number of consecutive failed attempts, or 0 when it is unknown.</summary>
    public int Attempt { get; } = attempt;

    /// <summary>Gets the delay before the next attempt, or <see langword="null"/> when no attempt follows.</summary>
    public TimeSpan? RetryDelay { get; } = retryDelay;
}
