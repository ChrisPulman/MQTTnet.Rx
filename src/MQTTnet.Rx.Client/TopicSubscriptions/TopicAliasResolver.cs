// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Restores the topic of received messages that carry only an MQTT 5 topic alias.</summary>
internal sealed class TopicAliasResolver
{
    /// <summary>Holds one resolver for each client, for as long as the client is alive.</summary>
    private static readonly ConditionalWeakTable<IMqttClient, TopicAliasResolver> Resolvers = [];

    /// <summary>Guards the alias table.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the topics that the broker assigned to aliases.</summary>
    private readonly Dictionary<ushort, string> _topics = [];

    /// <summary>Whether this resolver sees every message of the client.</summary>
    private bool _isAttached;

    /// <summary>Gets the resolver of a client.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <returns>The resolver, which forgets its aliases when the client connects again.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static TopicAliasResolver For(IMqttClient client) => Resolvers.GetValue(client, Create);

    /// <summary>Records the alias of a message, or replaces a missing topic with the one its alias stands for.</summary>
    /// <param name="args">The received message.</param>
    /// <returns>The same instance.</returns>
    internal MqttApplicationMessageReceivedEventArgs Resolve(MqttApplicationMessageReceivedEventArgs args)
    {
        var message = args.ApplicationMessage;
        if (message.TopicAlias == 0)
        {
            return args;
        }

        lock (_gate)
        {
            if (!string.IsNullOrEmpty(message.Topic))
            {
                _topics[message.TopicAlias] = message.Topic;
            }
            else if (_topics.TryGetValue(message.TopicAlias, out var topic))
            {
                message.Topic = topic;
            }
        }

        return args;
    }

    /// <summary>Creates the resolver of a client.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <returns>The resolver.</returns>
    private static TopicAliasResolver Create(IMqttClient client)
    {
        var resolver = new TopicAliasResolver();
        client.ConnectingAsync += args => resolver.OnConnectingAsync(client, args.ClientOptions);
        return resolver;
    }

    /// <summary>Forgets every alias, because aliases end with their connection. The connecting event precedes every
    /// message of the next one.</summary>
    /// <param name="client">The MQTT client.</param>
    /// <param name="options">The options of the new connection.</param>
    /// <returns>A completed task.</returns>
    private Task OnConnectingAsync(IMqttClient client, MqttClientOptions options)
    {
        bool mustAttach;
        lock (_gate)
        {
            _topics.Clear();
            mustAttach = options.TopicAliasMaximum != 0 && !_isAttached;
            _isAttached |= mustAttach;
        }

        // The broker can define an alias with a message that no pipeline waits for, and send only the alias later.
        if (mustAttach)
        {
            client.ApplicationMessageReceivedAsync += OnMessageAsync;
        }

        return Task.CompletedTask;
    }

    /// <summary>Records or resolves the alias of a message.</summary>
    /// <param name="args">The received message.</param>
    /// <returns>A completed task.</returns>
    private Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        _ = Resolve(args);
        return Task.CompletedTask;
    }
}
