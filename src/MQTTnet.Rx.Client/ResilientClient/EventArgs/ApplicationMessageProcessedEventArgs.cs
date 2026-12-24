// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides data for processing an application message.</summary>
/// <param name="applicationMessage">The application message that was processed. Cannot be null.</param>
/// <param name="exception">The exception that occurred during message processing, or null if the message was processed
/// successfully.</param>
/// <param name="publishResult">The answer of the server, or null when the message was not sent.</param>
[System.Diagnostics.DebuggerDisplay("ApplicationMessageProcessedEventArgs: {ApplicationMessage}")]
public sealed class ApplicationMessageProcessedEventArgs(
    ResilientMqttApplicationMessage applicationMessage,
    Exception? exception,
    MqttClientPublishResult? publishResult) : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="ApplicationMessageProcessedEventArgs"/> class without a server answer.</summary>
    /// <param name="applicationMessage">The processed message.</param>
    /// <param name="exception">The failure, if any.</param>
    /// <exception cref="ArgumentNullException"><paramref name="applicationMessage"/> is <see langword="null"/>.</exception>
    public ApplicationMessageProcessedEventArgs(ResilientMqttApplicationMessage applicationMessage, Exception? exception)
        : this(applicationMessage, exception, null)
    {
    }

    /// <summary>Gets the MQTT application message associated with this instance.</summary>
    public ResilientMqttApplicationMessage ApplicationMessage { get; } =
        applicationMessage ?? throw new ArgumentNullException(nameof(applicationMessage));

    /// <summary>Gets the exception that caused the current operation to fail, if any.</summary>
    public Exception? Exception { get; } = exception;

    /// <summary>Gets the answer of the server, or <see langword="null"/> when the message was not sent.</summary>
    public MqttClientPublishResult? PublishResult { get; } = publishResult;

    /// <summary>Gets a value indicating whether the server accepted the message.</summary>
    /// <remarks>An accepted QoS 0 message was sent, but the server does not confirm it.</remarks>
    public bool IsSuccess => Exception is null && PublishResult is { IsSuccess: true };
}
