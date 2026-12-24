// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Internal;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Provides a resilient MQTT client with queued delivery and automatic reconnection.</summary>
/// <remarks>One background run keeps the connection, sends subscription changes and publishes the queue. All public
/// members are thread-safe.</remarks>
internal sealed partial class ResilientMqttClient : Disposable, IResilientMqttClient
{
    /// <summary>Provides diagnostics for this client.</summary>
    private readonly MqttNetSourceLogger _logger;

    /// <summary>Raises message interception notifications.</summary>
    private readonly AsyncEvent<InterceptingPublishMessageEventArgs> _interceptingPublishMessageEvent = new();

    /// <summary>Raises processed-message notifications.</summary>
    private readonly AsyncEvent<ApplicationMessageProcessedEventArgs> _applicationMessageProcessedEvent = new();

    /// <summary>Raises skipped-message notifications.</summary>
    private readonly AsyncEvent<ApplicationMessageSkippedEventArgs> _applicationMessageSkippedEvent = new();

    /// <summary>Raises received-message notifications for awaited registrations.</summary>
    private readonly AsyncEvent<MqttApplicationMessageReceivedEventArgs> _applicationMessageReceivedEvent = new();

    /// <summary>Raises connected notifications for awaited registrations.</summary>
    private readonly AsyncEvent<MqttClientConnectedEventArgs> _connectedEvent = new();

    /// <summary>Raises failed-connection notifications.</summary>
    private readonly AsyncEvent<ConnectingFailedEventArgs> _connectingFailedEvent = new();

    /// <summary>Raises connection-state change notifications.</summary>
    private readonly AsyncEvent<EventArgs> _connectionStateChangedEvent = new();

    /// <summary>Raises disconnected notifications for awaited registrations.</summary>
    private readonly AsyncEvent<MqttClientDisconnectedEventArgs> _disconnectedEvent = new();

    /// <summary>Raises subscription synchronization failure notifications.</summary>
    private readonly AsyncEvent<ResilientProcessFailedEventArgs> _synchronizingSubscriptionsFailedEvent = new();

    /// <summary>Raises subscription change notifications.</summary>
    private readonly AsyncEvent<SubscriptionsChangedEventArgs> _subscriptionsChangedEvent = new();

    /// <summary>Stores application messages pending publication.</summary>
    private readonly ResilientMessageQueue _messageQueue = new();

    /// <summary>Keeps the message queue and its storage consistent.</summary>
    private readonly AsyncLock _messageQueueLock = new();

    /// <summary>Stores the active subscriptions and the pending changes.</summary>
    private readonly SubscriptionStore _subscriptions = new();

    /// <summary>Identifies the callback that the current code runs in.</summary>
    private readonly AsyncLocal<CallbackScope?> _callback = new();

    /// <summary>Remembers the servers that redirects named.</summary>
    private readonly ServerRedirectState _redirects;

    /// <summary>Guards the run and publisher references. It is never held during a wait or a cancellation.</summary>
    private readonly Lock _lifecycleLock = new();

    /// <summary>The current or most recent run.</summary>
    private BackgroundOperation? _run;

    /// <summary>The current or most recent publisher.</summary>
    private BackgroundOperation? _publisher;

    /// <summary>The DISCONNECT packet that ends the run, or <see langword="null"/> to send none.</summary>
    private MqttClientDisconnectOptions? _disconnectOptions;

    /// <summary>Indicates whether a run is started and not asked to stop.</summary>
    private volatile bool _isStarted;

    /// <summary>Manages persistent queued-message storage.</summary>
    private ResilientMqttClientStorageManager? _storageManager;

    /// <summary>Initializes a new instance of the <see cref="ResilientMqttClient"/> class.</summary>
    /// <param name="mqttClient">The underlying MQTT client to be used for communication. Cannot be null.</param>
    /// <param name="logger">The logger instance used for diagnostic and operational logging. Cannot be null.</param>
    /// <exception cref="ArgumentNullException">Thrown if mqttClient or logger is null.</exception>
    public ResilientMqttClient(IMqttClient mqttClient, IMqttNetLogger logger)
    {
        InternalClient = mqttClient ?? throw new ArgumentNullException(nameof(mqttClient));

        ArgumentNullException.ThrowIfNull(logger);

        _logger = logger.WithSource(nameof(ResilientMqttClient));
        _redirects = new(InternalClient, _logger);
        ServerKeepAlive.Follow(InternalClient);

        InternalClient.ApplicationMessageReceivedAsync += HandleApplicationMessageReceivedAsync;
        InternalClient.ConnectedAsync += HandleConnectedAsync;
        InternalClient.DisconnectedAsync += HandleDisconnectedAsync;
    }

    /// <summary>Gets the underlying MQTT client instance used for low-level operations.</summary>
    /// <remarks>Operations on this client bypass the queue and the stored subscriptions.</remarks>
    public IMqttClient InternalClient { get; }

    /// <summary>Gets a value indicating whether the client is currently connected.</summary>
    public bool IsConnected => !IsDisposed && InternalClient.IsConnected;

    /// <summary>Gets a value indicating whether the client is started and keeps its connection.</summary>
    public bool IsStarted => _isStarted;

    /// <summary>Gets the options used to configure the resilient MQTT client.</summary>
    public ResilientMqttClientOptions? Options { get; internal set; }

    /// <summary>Gets the number of messages pending publication.</summary>
    public int PendingApplicationMessagesCount => _messageQueue.Count;

    /// <summary>Gets the subscriptions restored when a connection is recovered.</summary>
    internal Dictionary<string, Packets.MqttTopicFilter> ReconnectSubscriptions => _subscriptions.Active;

    /// <summary>Sends a ping request to the server to verify connectivity asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the ping operation.</param>
    /// <returns>A task that represents the asynchronous ping operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task PingAsync(CancellationToken cancellationToken = default) => InternalClient.PingAsync(cancellationToken);

    /// <summary>Assigns the queued-message storage coordinator.</summary>
    /// <param name="storage">The persistence provider.</param>
    internal void SetStorage(IResilientMqttClientStorage storage) => _storageManager = new(storage);

    /// <summary>Adds an awaited publish-message interception handler.</summary>
    /// <param name="handler">The handler to invoke before a queued message is published.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void AddInterceptPublishMessageHandler(
        Func<InterceptingPublishMessageEventArgs, Task> handler) =>
        _interceptingPublishMessageEvent.AddHandler(handler);

    /// <summary>Removes an awaited publish-message interception handler.</summary>
    /// <param name="handler">The handler to remove.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void RemoveInterceptPublishMessageHandler(
        Func<InterceptingPublishMessageEventArgs, Task> handler) =>
        _interceptingPublishMessageEvent.RemoveHandler(handler);

    /// <summary>Creates a timeout token linked to the specified token.</summary>
    /// <param name="linkedToken">The cancellation token to link to the new token source.</param>
    /// <returns>A timeout token source linked to <paramref name="linkedToken"/>.</returns>
    private CancellationTokenSource NewTimeoutToken(in CancellationToken linkedToken)
    {
        var newTimeoutToken = CancellationTokenSource.CreateLinkedTokenSource(linkedToken);
        newTimeoutToken.CancelAfter(TimerLimits.Limit(Options!.ClientOptions!.Timeout));
        return newTimeoutToken;
    }
}
