// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Defines the notifications that a topic hub sends to one topic of a pipeline.</summary>
internal interface ITopicSubscriber
{
    /// <summary>Gets a value indicating whether the hub keeps trying when the broker subscription fails.</summary>
    bool RetryOnError { get; }

    /// <summary>Gets the <see cref="System.Diagnostics.Stopwatch"/> timestamp up to which messages are too old for this subscriber.</summary>
    long ListeningSince { get; }

    /// <summary>Receives a message that matches the topic filter.</summary>
    /// <param name="message">The received message.</param>
    void OnMessage(MqttApplicationMessageReceivedEventArgs message);

    /// <summary>Receives the failure of the broker subscription, after which the hub sends nothing more.</summary>
    /// <param name="error">The failure.</param>
    void OnFailure(Exception error);

    /// <summary>Receives the last message of a hub that this subscriber left while others still use it.</summary>
    /// <param name="message">The message, which the hub offers again when the subscriber returns.</param>
    void OnReleased(MqttApplicationMessageReceivedEventArgs message);
}
