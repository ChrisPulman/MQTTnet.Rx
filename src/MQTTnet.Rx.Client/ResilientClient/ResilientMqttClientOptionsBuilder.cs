// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Builds the options used by a resilient MQTT client.</summary>
/// <remarks>This builder enables fluent configuration of various MQTT client options, including message
/// buffering, reconnect behavior, and storage. It supports both direct assignment of MqttClientOptions and
/// configuration via MqttClientOptionsBuilder, but only one approach can be used per instance. Attempting to use both
/// will result in an exception. The builder pattern allows for chaining configuration methods before calling Build to
/// create a finalized ResilientMqttClientOptions instance.</remarks>
[System.Diagnostics.DebuggerDisplay("ResilientMqttClientOptionsBuilder: {_options}")]
public class ResilientMqttClientOptionsBuilder
{
    /// <summary>Stores the options being configured.</summary>
    private readonly ResilientMqttClientOptions _options = new();

    /// <summary>Stores the builder used to construct MQTT client options.</summary>
    private MqttClientOptionsBuilder? _clientOptionsBuilder;

    /// <summary>Sets the maximum number of pending messages.</summary>
    /// <param name="value">The maximum number of pending messages allowed. Must be a non-negative integer.</param>
    /// <returns>The current <see cref="ResilientMqttClientOptionsBuilder"/> instance for method chaining.</returns>
    /// <remarks>If the number of pending messages reaches the specified limit, additional messages may be
    /// rejected or dropped until space becomes available. This setting can be used to control memory usage and
    /// backpressure in high-throughput scenarios.</remarks>
    public ResilientMqttClientOptionsBuilder WithMaxPendingMessages(int value)
    {
        _options.MaxPendingMessages = value;
        return this;
    }

    /// <summary>Sets the strategy to use when the pending messages queue exceeds its capacity.</summary>
    /// <param name="value">The overflow strategy to apply when the pending messages queue is full.</param>
    /// <returns>The current <see cref="ResilientMqttClientOptionsBuilder"/> instance for method chaining.</returns>
    /// <remarks>Use this method to control how the client handles situations where the number of pending
    /// messages exceeds the configured limit. The chosen strategy determines whether new messages are dropped, oldest
    /// messages are removed, or another policy is applied.</remarks>
    public ResilientMqttClientOptionsBuilder WithPendingMessagesOverflowStrategy(
        MqttPendingMessagesOverflowStrategy value)
    {
        _options.PendingMessagesOverflowStrategy = value;
        return this;
    }

    /// <summary>Sets the delay between automatic reconnection attempts.</summary>
    /// <param name="value">The time interval to wait before each automatic reconnection attempt. Must be a non-negative
    /// duration.</param>
    /// <returns>The current <see cref="ResilientMqttClientOptionsBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
    /// <remarks>Use this method to configure the reconnection backoff period for the MQTT client. Setting an
    /// appropriate delay can help avoid rapid reconnection attempts in unstable network conditions. The client waits
    /// 24 days at most.</remarks>
    public ResilientMqttClientOptionsBuilder WithAutoReconnectDelay(in TimeSpan value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
        _options.AutoReconnectDelay = value;
        return this;
    }

    /// <summary>Sets the storage provider to be used for persisting client state and messages.</summary>
    /// <param name="value">The storage implementation that handles persistence for the MQTT client. Cannot be
    /// null.</param>
    /// <returns>The current <see cref="ResilientMqttClientOptionsBuilder"/> instance for method chaining.</returns>
    /// <remarks>Use this method to specify a custom storage mechanism for message persistence and state
    /// recovery. Providing a storage implementation is required for features such as reliable message delivery and
    /// session recovery after disconnections.</remarks>
    public ResilientMqttClientOptionsBuilder WithStorage(IResilientMqttClientStorage value)
    {
        _options.Storage = value;
        return this;
    }

    /// <summary>Sets the MQTT client options to use for the connection.</summary>
    /// <param name="value">The client options to apply to the MQTT connection. Cannot be null.</param>
    /// <returns>The current builder instance with the specified client options applied.</returns>
    /// <exception cref="InvalidOperationException">Thrown if client options have already been set using a client
    /// options builder.</exception>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="value"/> is null.</exception>
    /// <remarks>This method cannot be used in combination with a client options builder. Only one approach to
    /// configuring client options can be used per builder instance.</remarks>
    public ResilientMqttClientOptionsBuilder WithClientOptions(MqttClientOptions value)
    {
        if (_clientOptionsBuilder is not null)
        {
            throw new InvalidOperationException(
                "Cannot use client options builder and client options at the same time.");
        }

        _options.ClientOptions = value ?? throw new ArgumentNullException(nameof(value));

        return this;
    }

    /// <summary>Configures the MQTT client options using the specified builder.</summary>
    /// <param name="builder">The builder used to configure MQTT client options. Cannot be null.</param>
    /// <returns>The current instance of <see cref="ResilientMqttClientOptionsBuilder"/> for method chaining.</returns>
    /// <exception cref="InvalidOperationException">Thrown if client options have already been set directly, as both a
    /// client options builder and direct client
    /// options cannot be used simultaneously.</exception>
    public ResilientMqttClientOptionsBuilder WithClientOptions(MqttClientOptionsBuilder builder)
    {
        if (_options.ClientOptions is not null)
        {
            throw new InvalidOperationException(
                "Cannot use client options builder and client options at the same time.");
        }

        _clientOptionsBuilder = builder;
        return this;
    }

    /// <summary>Configures the underlying MQTT client options using the specified configuration action.</summary>
    /// <param name="options">An action that receives an <see cref="MqttClientOptionsBuilder"/> to configure client
    /// options. Cannot be null.</param>
    /// <returns>The current <see cref="ResilientMqttClientOptionsBuilder"/> instance for method chaining.</returns>
    /// <remarks>This method allows customization of MQTT client options before building the resilient client.
    /// Multiple calls will apply additional configuration to the same options builder instance.</remarks>
    public ResilientMqttClientOptionsBuilder WithClientOptions(
        Action<MqttClientOptionsBuilder> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _clientOptionsBuilder ??= new MqttClientOptionsBuilder();

        options(_clientOptionsBuilder);
        return this;
    }

    /// <summary>Sets the maximum number of topic filters in a subscribe or unsubscribe packet.</summary>
    /// <param name="value">The maximum number of topic filters permitted in a single SUBSCRIBE or UNSUBSCRIBE packet.
    /// Must be a positive
    /// integer.</param>
    /// <returns>The current <see cref="ResilientMqttClientOptionsBuilder"/> instance with the updated
    /// setting.</returns>
    /// <remarks>Use this method to control the maximum number of topic filters that can be included in a
    /// single SUBSCRIBE or UNSUBSCRIBE packet sent by the client. This setting may be constrained by the MQTT broker's
    /// capabilities or protocol version.</remarks>
    public ResilientMqttClientOptionsBuilder WithMaxTopicFiltersInSubscribeUnsubscribePackets(
        int value)
    {
        _options.MaxTopicFiltersInSubscribeUnsubscribePackets = value;
        return this;
    }

    /// <summary>Sets the interval at which the connection status is checked.</summary>
    /// <param name="value">The interval. The client waits one millisecond at least and 24 days at most.</param>
    /// <returns>The current builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
    public ResilientMqttClientOptionsBuilder WithConnectionCheckInterval(in TimeSpan value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
        _options.ConnectionCheckInterval = value;
        return this;
    }

    /// <summary>Sets the policy for the delay and number of reconnection attempts.</summary>
    /// <param name="value">The policy.</param>
    /// <returns>The current builder.</returns>
    public ResilientMqttClientOptionsBuilder WithReconnectPolicy(MqttReconnectPolicy value)
    {
        _options.ReconnectPolicy = value;
        return this;
    }

    /// <summary>Sets the delay before a message is sent again after a failed attempt.</summary>
    /// <param name="value">The delay. The client waits 24 days at most.</param>
    /// <returns>The current builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
    public ResilientMqttClientOptionsBuilder WithPublishRetryDelay(in TimeSpan value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
        _options.PublishRetryDelay = value;
        return this;
    }

    /// <summary>Sets the number of failed attempts after which a message is dropped.</summary>
    /// <param name="value">The number of attempts, or 0 for no limit.</param>
    /// <returns>The current builder.</returns>
    public ResilientMqttClientOptionsBuilder WithMaxPublishAttempts(int value)
    {
        _options.MaxPublishAttempts = value;
        return this;
    }

    /// <summary>Sets the decision to send a refused message again.</summary>
    /// <param name="value">Returns <see langword="true"/> to send the message again.</param>
    /// <returns>The current builder.</returns>
    public ResilientMqttClientOptionsBuilder WithPublishRetryPolicy(Func<MqttClientPublishResult, bool> value)
    {
        _options.ShouldRetryPublish = value;
        return this;
    }

    /// <summary>Sets the clock for reconnect delays, retry delays and message expiry.</summary>
    /// <param name="value">The clock.</param>
    /// <returns>The current builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public ResilientMqttClientOptionsBuilder WithTimeProvider(TimeProvider value)
    {
        _options.TimeProvider = value ?? throw new ArgumentNullException(nameof(value));
        return this;
    }

    /// <summary>Sets the decision to follow a server redirect.</summary>
    /// <param name="value">Gets the redirect and the current client options. It returns the options for the other server, or
    /// <see langword="null"/> to stay with the current one.</param>
    /// <returns>The current builder.</returns>
    public ResilientMqttClientOptionsBuilder WithServerRedirect(Func<MqttServerRedirect, MqttClientOptions, MqttClientOptions?> value)
    {
        _options.ServerRedirectHandler = value;
        return this;
    }

    /// <summary>Stores the queue in a file that survives a restart of the process.</summary>
    /// <param name="filePath">The path of the file. Give each client its own file.</param>
    /// <returns>The current builder.</returns>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is empty.</exception>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public ResilientMqttClientOptionsBuilder WithFileStorage(string filePath) => WithStorage(new FileResilientMqttClientStorage(filePath));

    /// <summary>Builds and returns a configured instance of the resilient MQTT client options.</summary>
    /// <returns>A <see cref="ResilientMqttClientOptions"/> instance containing the configured client options.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the client options are not set or are null.</exception>
    public ResilientMqttClientOptions Build()
    {
        if (_clientOptionsBuilder is not null)
        {
            _options.ClientOptions = _clientOptionsBuilder.Build();
        }

        if (_options.ClientOptions is null)
        {
            throw new InvalidOperationException("The Client Options cannot be null.");
        }

        return _options;
    }
}
