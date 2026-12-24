// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Edits the filter of the message list.</summary>
internal sealed partial class MessageFilterViewModel : ViewModelBase
{
    /// <summary>Stores the topic filter or a part of the topic.</summary>
    [Reactive]
    private string _topic = string.Empty;

    /// <summary>Stores a part of the payload.</summary>
    [Reactive]
    private string _text = string.Empty;

    /// <summary>Stores a part of the publisher's client identifier.</summary>
    [Reactive]
    private string _client = string.Empty;

    /// <summary>Stores the required quality of service.</summary>
    [Reactive]
    private Choice<MqttQualityOfServiceLevel?> _qualityOfService;

    /// <summary>Stores the required retain flag.</summary>
    [Reactive]
    private Choice<bool?> _retain;

    /// <summary>Stores the required place of observation.</summary>
    [Reactive]
    private Choice<MessageOrigin?> _origin;

    /// <summary>Initializes a new instance of the <see cref="MessageFilterViewModel"/> class.</summary>
    internal MessageFilterViewModel()
    {
        _qualityOfService = QualityOfServiceChoices[0];
        _retain = RetainChoices[0];
        _origin = OriginChoices[0];
    }

    /// <summary>Gets the choices for the place of observation.</summary>
    public IReadOnlyList<Choice<MessageOrigin?>> OriginChoices { get; } =
        [new("Client and broker", null), new("Toolkit client", MessageOrigin.Client), new("Embedded broker", MessageOrigin.Broker)];

    /// <summary>Gets the choices for the quality of service.</summary>
    public IReadOnlyList<Choice<MqttQualityOfServiceLevel?>> QualityOfServiceChoices { get; } =
    [
        new("Any QoS", null),
        new("QoS 0", MqttQualityOfServiceLevel.AtMostOnce),
        new("QoS 1", MqttQualityOfServiceLevel.AtLeastOnce),
        new("QoS 2", MqttQualityOfServiceLevel.ExactlyOnce),
    ];

    /// <summary>Gets the choices for the retain flag.</summary>
    public IReadOnlyList<Choice<bool?>> RetainChoices { get; } =
        [new("Retained or not", null), new("Retained", true), new("Not retained", false)];

    /// <summary>Creates the filter represented by the editors.</summary>
    /// <returns>The filter.</returns>
    internal MessageFilter Build() =>
        new(new TopicPattern(Topic), Text.Trim(), Client.Trim(), QualityOfService.Value, Retain.Value, Origin.Value);

    /// <summary>Clears every condition.</summary>
    internal void Reset()
    {
        Topic = string.Empty;
        Text = string.Empty;
        Client = string.Empty;
        QualityOfService = QualityOfServiceChoices[0];
        Retain = RetainChoices[0];
        Origin = OriginChoices[0];
    }
}
