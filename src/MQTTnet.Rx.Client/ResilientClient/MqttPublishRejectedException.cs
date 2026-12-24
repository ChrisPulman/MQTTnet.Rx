// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>The exception that reports a publication the server refused.</summary>
[System.Diagnostics.DebuggerDisplay("MqttPublishRejectedException: {Message}")]
public sealed class MqttPublishRejectedException : MqttCommunicationException
{
    /// <summary>Initializes a new instance of the <see cref="MqttPublishRejectedException"/> class.</summary>
    public MqttPublishRejectedException()
        : base("The broker refused the message.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttPublishRejectedException"/> class.</summary>
    /// <param name="message">The exception message.</param>
    public MqttPublishRejectedException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttPublishRejectedException"/> class.</summary>
    /// <param name="message">The exception message.</param>
    /// <param name="innerException">The cause of the refusal.</param>
    public MqttPublishRejectedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttPublishRejectedException"/> class.</summary>
    /// <param name="publishResult">The refusal returned by the broker.</param>
    /// <exception cref="ArgumentNullException"><paramref name="publishResult"/> is <see langword="null"/>.</exception>
    public MqttPublishRejectedException(MqttClientPublishResult publishResult)
        : base(CreateMessage(publishResult)) => PublishResult = publishResult;

    /// <summary>Gets the refusal returned by the broker, when one is available.</summary>
    public MqttClientPublishResult? PublishResult { get; }

    /// <summary>Describes the refusal.</summary>
    /// <param name="publishResult">The refusal returned by the broker.</param>
    /// <returns>The exception message.</returns>
    private static string CreateMessage(MqttClientPublishResult publishResult)
    {
        ArgumentNullException.ThrowIfNull(publishResult);
        return string.IsNullOrEmpty(publishResult.ReasonString)
            ? $"The broker refused the message: {publishResult.ReasonCode}."
            : $"The broker refused the message: {publishResult.ReasonCode} ({publishResult.ReasonString}).";
    }
}
