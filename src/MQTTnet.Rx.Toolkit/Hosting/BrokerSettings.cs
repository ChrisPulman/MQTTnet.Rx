// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Server;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Holds the optional settings of the embedded broker. The initial values are the defaults of MQTTnet.</summary>
internal sealed record BrokerSettings
{
    /// <summary>The initial limit of the messages that wait for one client.</summary>
    internal const int DefaultMaxPendingMessages = 1_000;

    /// <summary>Gets the limits sent to MQTT 5 clients.</summary>
    public MqttAdvertisedCapabilities Capabilities { get; init; } = new();

    /// <summary>Gets the required credentials, or null when every client can connect.</summary>
    public BrokerCredentials? Credentials { get; init; }

    /// <summary>Gets the number of messages that can wait for one client.</summary>
    public int MaxPendingMessages { get; init; } = DefaultMaxPendingMessages;

    /// <summary>Gets the message that is discarded when too many messages wait for a client.</summary>
    public MqttPendingMessagesOverflowStrategy OverflowStrategy { get; init; }

    /// <summary>Gets a value indicating whether sessions stay when their client disconnects.</summary>
    public bool PersistentSessions { get; init; }

    /// <summary>Gets the JSON file that keeps retained messages between two runs, or null to keep them in memory.</summary>
    public string? RetainedMessageFile { get; init; }

    /// <summary>Gets the time between two publications of the system topics, or null to publish none.</summary>
    public TimeSpan? SystemTopicInterval { get; init; }

    /// <summary>Gets the encrypted endpoint, or null for none.</summary>
    public BrokerTls? Tls { get; init; }
}
