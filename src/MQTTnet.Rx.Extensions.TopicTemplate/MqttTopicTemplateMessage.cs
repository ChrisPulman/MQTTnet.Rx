// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.TopicTemplate.Reactive;
#else
namespace MQTTnet.Rx.Extensions.TopicTemplate;
#endif

/// <summary>Represents a received message together with the template parameters of its topic.</summary>
/// <param name="Message">The received message.</param>
/// <param name="Parameters">The parameter values by name.</param>
[System.Diagnostics.DebuggerDisplay("MqttTopicTemplateMessage: {Message.Topic}")]
public sealed record MqttTopicTemplateMessage(
    MqttApplicationMessage Message,
    IReadOnlyDictionary<string, string> Parameters);
