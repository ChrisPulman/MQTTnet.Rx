// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Configures an MQTT 5 request and the wait for its response.</summary>
[System.Diagnostics.DebuggerDisplay("MqttRequestOptions: {ResponseTopic} within {Timeout}")]
public sealed record MqttRequestOptions
{
    /// <summary>The default number of seconds to wait for a response.</summary>
    private const int DefaultTimeoutSeconds = 30;

    /// <summary>Gets the default options.</summary>
    public static MqttRequestOptions Default { get; } = new();

    /// <summary>
    /// Gets the topic on which the response is expected, or <see langword="null"/> to use a new topic for each request.
    /// The client stays subscribed to an explicit topic, so that concurrent requests can share it.
    /// </summary>
    public string? ResponseTopic { get; init; }

    /// <summary>
    /// Gets the topic levels before the generated part of a new response topic. A broker that restricts response
    /// topics supplies the prefix as the response information of its CONNACK packet.
    /// </summary>
    public string ResponseTopicPrefix { get; init; } = "mqttnet-rx/response";

    /// <summary>Gets the longest wait for the subscription, the publication and the response together.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

    /// <summary>Gets the highest quality of service at which the broker may deliver the response.</summary>
    public MqttQualityOfServiceLevel ResponseQualityOfServiceLevel { get; init; } =
        MqttQualityOfServiceLevel.AtLeastOnce;

    /// <summary>Gets the clock that measures the timeout.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
