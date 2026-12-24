// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;
using ReactiveUI.Primitives.Disposables;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Connects topic hubs to an MQTT client.</summary>
/// <param name="client">The MQTT client.</param>
internal sealed class RawTopicSubscriptionClient(IMqttClient client) : ITopicSubscriptionClient
{
    /// <summary>The time limit for clients without options, which matches the MQTTnet default.</summary>
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(100);

    /// <summary>Restores the topics of messages that carry only an alias.</summary>
    private readonly TopicAliasResolver _aliases = TopicAliasResolver.For(client);

    /// <inheritdoc/>
    public IDisposable Attach(Action<MqttApplicationMessageReceivedEventArgs> onMessage, Action<bool> onConnected)
    {
        Func<MqttApplicationMessageReceivedEventArgs, Task> messageHandler = args =>
        {
            _aliases.Resolve(args.ApplicationMessage);
            onMessage(args);
            return Task.CompletedTask;
        };
        Func<MqttClientConnectedEventArgs, Task> connectedHandler = args =>
        {
            onConnected(args.ConnectResult.IsSessionPresent);
            return Task.CompletedTask;
        };
        client.ApplicationMessageReceivedAsync += messageHandler;
        client.ConnectedAsync += connectedHandler;
        return Scope.Create(
            (Client: client, MessageHandler: messageHandler, ConnectedHandler: connectedHandler),
            static state =>
            {
                state.Client.ApplicationMessageReceivedAsync -= state.MessageHandler;
                state.Client.ConnectedAsync -= state.ConnectedHandler;
            });
    }

    /// <inheritdoc/>
    /// <exception cref="MqttCommunicationTimedOutException">The broker did not answer within the timeout of the client options.</exception>
    /// <exception cref="MqttSubscriptionRejectedException">The broker refused the subscription.</exception>
    public async Task SubscribeAsync(TopicSubscriptionRequest request, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        // MQTTnet applies its own time limit only to requests without a cancellable token.
        using var timeout = new CancellationTokenSource(client.Options?.Timeout ?? DefaultTimeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        MqttClientSubscribeResult result;
        try
        {
            result = await client.SubscribeAsync(request.ToOptions(), linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            throw new MqttCommunicationTimedOutException(exception);
        }

        foreach (var item in result.Items)
        {
            if (item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2)
            {
                throw new MqttSubscriptionRejectedException(result);
            }
        }
    }

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task UnsubscribeAsync(string topic) => client.UnsubscribeAsync(topic);
}
