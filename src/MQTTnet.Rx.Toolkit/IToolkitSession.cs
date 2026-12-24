// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit;

/// <summary>
/// Connects the Toolkit client, runs the embedded broker, and reports everything they observe. The sequences deliver one notification at a
/// time on background threads and end when the session is disposed.
/// </summary>
internal interface IToolkitSession : IDisposable, IAsyncDisposable
{
    /// <summary>Gets the running embedded broker, or null while it is stopped.</summary>
    EmbeddedBroker? Broker { get; }

    /// <summary>Gets the running embedded broker, followed by each start (the new broker) and stop (null).</summary>
    IObservable<EmbeddedBroker?> BrokerChanges { get; }

    /// <summary>Gets the decoded packets exchanged by the embedded broker and its clients.</summary>
    IObservable<BrokerPacket> BrokerPackets { get; }

    /// <summary>Gets the raw packets sent and received by the client.</summary>
    IObservable<ClientPacket> ClientPackets { get; }

    /// <summary>Gets the latest connection change, followed by each later change.</summary>
    IObservable<ConnectionEvent> Connection { get; }

    /// <summary>Gets the latest answer to a connection request. It is updated before the matching connection change is published.</summary>
    ConnectAttempt? LastConnect { get; }

    /// <summary>Gets or sets the least important MQTTnet message that is written to the log.</summary>
    LibraryLogLevel LibraryLogLevel { get; set; }

    /// <summary>Gets the log entries.</summary>
    IObservable<MqttLogEntry> Log { get; }

    /// <summary>Gets the application messages received by the client and by the embedded broker.</summary>
    IObservable<ObservedMessage> Messages { get; }

    /// <summary>Gets the subscriptions requested since the client connected.</summary>
    SubscriptionRegistry Subscriptions { get; }

    /// <summary>Closes the current connection and opens another one.</summary>
    /// <param name="request">The requested connection.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>A task that completes when the broker has accepted the connection.</returns>
    /// <exception cref="InvalidOperationException">The broker refused the connection.</exception>
    /// <exception cref="TimeoutException">The broker did not answer within the timeout of the client options.</exception>
    Task ConnectAsync(ConnectRequest request, CancellationToken cancellationToken);

    /// <summary>Closes the current connection and stops automatic reconnects.</summary>
    /// <param name="cancellationToken">Cancels waiting for the transport. The client is released in every case.</param>
    /// <returns>A task that completes when the client is released.</returns>
    Task DisconnectAsync(CancellationToken cancellationToken);

    /// <summary>Sends PINGREQ and waits for PINGRESP.</summary>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The round-trip time.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened.</exception>
    Task<TimeSpan> PingAsync(CancellationToken cancellationToken);

    /// <summary>Publishes a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The broker's answer.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened, or the broker refused the message.</exception>
    Task<MqttClientPublishResult> PublishAsync(MqttApplicationMessage message, CancellationToken cancellationToken);

    /// <summary>Publishes a message without a log entry, for the many messages of a replay or a repeated measurement.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The broker's answer.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened, or the broker refused the message.</exception>
    Task<MqttClientPublishResult> PublishWithoutLogAsync(MqttApplicationMessage message, CancellationToken cancellationToken);

    /// <summary>Sends enhanced-authentication data on the open connection.</summary>
    /// <param name="step">The data to send.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>A task that completes when the packet has been sent.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened, or the reason code belongs to the broker.</exception>
    Task SendEnhancedAuthenticationExchangeDataAsync(EnhancedAuthenticationStepViewModel step, CancellationToken cancellationToken);

    /// <summary>Starts the embedded broker. A running broker with other options is stopped first.</summary>
    /// <param name="options">The broker options.</param>
    /// <param name="cancellationToken">Cancels waiting for a running broker.</param>
    /// <returns>A task that completes when the broker accepts clients.</returns>
    Task StartEmbeddedServerAsync(EmbeddedBrokerOptions options, CancellationToken cancellationToken);

    /// <summary>Starts publishing a PLC structure through the connected client.</summary>
    /// <param name="configuration">The structure configuration.</param>
    /// <param name="cancellationToken">Cancels waiting for other lifecycle changes.</param>
    /// <returns>A task that completes when publishing has started.</returns>
    /// <exception cref="PlatformNotSupportedException">This build has no ADS driver.</exception>
    Task StartTwinCatBridgeAsync(TwinCatBridgeViewModel configuration, CancellationToken cancellationToken);

    /// <summary>Stops the embedded broker and disconnects its clients.</summary>
    /// <param name="cancellationToken">Cancels waiting for the clients. The broker is released in every case.</param>
    /// <returns>A task that completes when the broker is released.</returns>
    Task StopEmbeddedServerAsync(CancellationToken cancellationToken);

    /// <summary>Stops publishing the PLC structure.</summary>
    /// <param name="cancellationToken">Cancels waiting for other lifecycle changes.</param>
    /// <returns>A task that completes when the ADS connection is released.</returns>
    Task StopTwinCatBridgeAsync(CancellationToken cancellationToken);

    /// <summary>Subscribes to a topic filter and lists it in <see cref="Subscriptions"/>.</summary>
    /// <param name="request">The requested subscription.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The listed subscription.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened, or the broker refused the filter.</exception>
    Task<SubscriptionEntry> SubscribeAsync(SubscriptionRequest request, CancellationToken cancellationToken);

    /// <summary>Unsubscribes from a topic filter and removes it from <see cref="Subscriptions"/>.</summary>
    /// <param name="topicFilter">The topic filter.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>A task that completes when the broker has answered.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened, or the broker refused the request.</exception>
    Task UnsubscribeAsync(string topicFilter, CancellationToken cancellationToken);
}
