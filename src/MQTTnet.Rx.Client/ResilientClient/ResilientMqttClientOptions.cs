// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Configures a resilient MQTT client.</summary>
/// <remarks>Use this class to customize how the resilient MQTT client manages connections, handles message
/// queuing, and interacts with persistent storage. Some properties, such as
/// MaxTopicFiltersInSubscribeUnsubscribePackets, may need to be adjusted to comply with broker-specific limitations
/// (for example, AWS limits this value to 8).</remarks>
[System.Diagnostics.DebuggerDisplay("ResilientMqttClientOptions: {ClientOptions}")]
public sealed class ResilientMqttClientOptions
{
    /// <summary>Provides the default delay before a reconnect attempt.</summary>
    private static readonly TimeSpan DefaultAutoReconnectDelay = TimeSpan.FromSeconds(5);

    /// <summary>Provides the default delay before a failed message is sent again.</summary>
    private static readonly TimeSpan DefaultPublishRetryDelay = TimeSpan.FromSeconds(1);

    /// <summary>Gets or sets the options used to configure the MQTT client connection.</summary>
    public MqttClientOptions? ClientOptions { get; set; }

    /// <summary>Gets or sets the delay between automatic reconnection attempts.</summary>
    /// <remarks>Set this property to control how long the system waits before initiating an automatic
    /// reconnection attempt. Adjusting this value can help balance responsiveness and resource usage in environments
    /// with frequent connection interruptions. The client waits 24 days at most.</remarks>
    public TimeSpan AutoReconnectDelay { get; set; } = DefaultAutoReconnectDelay;

    /// <summary>Gets or sets the policy for the delay and number of reconnection attempts.</summary>
    /// <remarks>Without a policy the client waits <see cref="AutoReconnectDelay"/> after every failed attempt and never
    /// gives up. When the policy refuses another attempt, the client is no longer started, but it keeps its queue and
    /// subscriptions for the next start.</remarks>
    public MqttReconnectPolicy? ReconnectPolicy { get; set; }

    /// <summary>Gets or sets the interval at which the connection status is checked.</summary>
    /// <remarks>The client waits one millisecond at least and 24 days at most.</remarks>
    public TimeSpan ConnectionCheckInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Gets or sets the storage used to persist queued messages.</summary>
    /// <remarks>Set this property to enable reliable message delivery and session recovery in scenarios where
    /// the client may disconnect or restart. If not set, message persistence and recovery features may be
    /// unavailable.</remarks>
    public IResilientMqttClientStorage? Storage { get; set; }

    /// <summary>Gets or sets the maximum number of messages pending delivery.</summary>
    public int MaxPendingMessages { get; set; } = int.MaxValue;

    /// <summary>Gets or sets the strategy to apply when the pending messages queue reaches its capacity.</summary>
    /// <remarks>Use this property to control how the client handles situations where the number of pending
    /// messages exceeds the allowed limit. The selected strategy determines whether new messages are dropped, old
    /// messages are removed, or another overflow behavior is applied. Choose a strategy that best fits your
    /// application's reliability and throughput requirements.</remarks>
    public MqttPendingMessagesOverflowStrategy PendingMessagesOverflowStrategy { get; set; } =
        MqttPendingMessagesOverflowStrategy.DropNewMessage;

    /// <summary>Gets or sets the maximum topic filters in a subscribe or unsubscribe packet.</summary>
    /// <remarks>This property can be used to enforce protocol limits or application-specific constraints on
    /// the number of topic filters that may be included in a single SUBSCRIBE or UNSUBSCRIBE operation. Setting this
    /// value to a lower number may help prevent excessively large packets or resource exhaustion.</remarks>
    public int MaxTopicFiltersInSubscribeUnsubscribePackets { get; set; } = int.MaxValue;

    /// <summary>Gets or sets the delay before a message is sent again after a failed attempt.</summary>
    /// <remarks>The client waits 24 days at most.</remarks>
    public TimeSpan PublishRetryDelay { get; set; } = DefaultPublishRetryDelay;

    /// <summary>Gets or sets the number of failed attempts after which a message is dropped, or 0 for no limit.</summary>
    /// <remarks>Attempts without a connection do not count.</remarks>
    public int MaxPublishAttempts { get; set; }

    /// <summary>Gets or sets the decision to send a refused message again, or <see langword="null"/> for the default.</summary>
    /// <remarks>By default the client repeats messages that were refused with an unspecified or implementation specific
    /// error, an exceeded quota or a used packet identifier. It drops messages that were refused for other reasons.</remarks>
    public Func<MqttClientPublishResult, bool>? ShouldRetryPublish { get; set; }

    /// <summary>Gets or sets the decision to follow a server redirect, or <see langword="null"/> to ignore redirects.</summary>
    /// <remarks>The handler gets the redirect and the current client options. It returns the options for the other server, or
    /// <see langword="null"/> to stay with the current one. Check the server reference before you send credentials to it.
    /// The client uses a temporary redirect for the next attempt and a permanent one until it is stopped.</remarks>
    public Func<MqttServerRedirect, MqttClientOptions, MqttClientOptions?>? ServerRedirectHandler { get; set; }

    /// <summary>Gets or sets the clock for reconnect delays, retry delays and message expiry.</summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;
}
