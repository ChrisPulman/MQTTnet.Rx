// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Connects topic hubs to a resilient MQTT client, which restores its subscriptions itself.</summary>
/// <param name="client">The resilient MQTT client.</param>
internal sealed class ResilientTopicSubscriptionClient(IResilientMqttClient client) : ITopicSubscriptionClient
{
    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public IDisposable Attach(Action<MqttApplicationMessageReceivedEventArgs> onMessage, Action<bool> onConnected) =>
        client.ApplicationMessageReceived.Subscribe(new MessageObserver(onMessage));

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task SubscribeAsync(TopicSubscriptionRequest request, TimeProvider timeProvider, CancellationToken cancellationToken) =>
        client.SubscribeAsync([request.Filter], cancellationToken);

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task UnsubscribeAsync(string topic) => client.UnsubscribeAsync([topic]);

    /// <summary>Forwards received messages and ignores the end of the message source.</summary>
    /// <param name="onMessage">Receives every message.</param>
    private sealed class MessageObserver(Action<MqttApplicationMessageReceivedEventArgs> onMessage) : IObserver<MqttApplicationMessageReceivedEventArgs>
    {
        /// <inheritdoc/>
        public void OnCompleted()
        {
            // The hub stays subscribed until its last pipeline ends.
        }

        /// <inheritdoc/>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public void OnError(Exception error) => System.Diagnostics.Trace.TraceError("The resilient client message source failed: {0}", error);

        /// <inheritdoc/>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public void OnNext(MqttApplicationMessageReceivedEventArgs value) => onMessage(value);
    }
}
