// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Protocol;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Creates resilient clients, options and messages for scripted tests.</summary>
internal static class ResilientClientTestSupport
{
    /// <summary>The upper bound of every wait.</summary>
    internal static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(20);

    /// <summary>The interval between checks of a polled condition.</summary>
    private static readonly TimeSpan PollingInterval = TimeSpan.FromMilliseconds(5);

    /// <summary>Creates a resilient client around a scripted transport.</summary>
    /// <param name="transport">The scripted transport.</param>
    /// <returns>The resilient client.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IResilientMqttClient CreateClient(IMqttClient transport) =>
        ResilientMqttClientFactory.Create(transport, new MqttClientFactory().DefaultLogger);

    /// <summary>Creates options with short delays.</summary>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ResilientMqttClientOptions CreateOptions() => CreateOptions(static _ => { });

    /// <summary>Creates options with short delays and applies changes.</summary>
    /// <param name="configure">Changes the options.</param>
    /// <returns>The options.</returns>
    internal static ResilientMqttClientOptions CreateOptions(Action<ResilientMqttClientOptions> configure)
    {
        var options = new ResilientMqttClientOptions
        {
            ClientOptions = new MqttClientOptionsBuilder().WithTcpServer("scripted-broker").Build(),
            AutoReconnectDelay = PollingInterval,
            ConnectionCheckInterval = PollingInterval,
        };
        configure(options);
        return options;
    }

    /// <summary>Creates a message that needs an acknowledgement.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The message.</returns>
    internal static ResilientMqttApplicationMessage CreateMessage(string topic) =>
        new() { ApplicationMessage = new() { Topic = topic, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce } };

    /// <summary>Creates an acknowledgement with a reason code.</summary>
    /// <param name="reasonCode">The reason code.</param>
    /// <returns>The publish result.</returns>
    internal static MqttClientPublishResult CreatePublishResult(MqttClientPublishReasonCode reasonCode) =>
        new(1, reasonCode, "scripted reason", []);

    /// <summary>Creates a SUBACK that gives every filter the same code.</summary>
    /// <param name="options">The subscribe request.</param>
    /// <param name="resultCode">The result code.</param>
    /// <returns>The subscribe result.</returns>
    internal static MqttClientSubscribeResult CreateSubscribeResult(MqttClientSubscribeOptions options, MqttClientSubscribeResultCode resultCode) =>
        new(1, options.TopicFilters.ConvertAll(filter => new MqttClientSubscribeResultItem(filter, resultCode)), string.Empty, []);

    /// <summary>Creates the arguments of a received message.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The event arguments.</returns>
    internal static MqttApplicationMessageReceivedEventArgs CreateReceivedMessage(string topic) =>
        new("scripted-client", new() { Topic = topic }, new MqttPublishPacket { Topic = topic }, null);

    /// <summary>Gets the topics of published messages.</summary>
    /// <param name="transport">The scripted transport.</param>
    /// <returns>The topics in publication order.</returns>
    internal static string GetPublishedTopics(ScriptedMqttClient transport)
    {
        List<string> topics = [];
        foreach (var message in transport.PublishedMessages.ToArray())
        {
            topics.Add(message.Topic);
        }

        return string.Join(',', topics);
    }

    /// <summary>Gets every topic that was sent in a SUBSCRIBE packet.</summary>
    /// <param name="transport">The scripted transport.</param>
    /// <returns>The topics in request order.</returns>
    internal static string GetSubscribedTopics(ScriptedMqttClient transport)
    {
        List<string> topics = [];
        foreach (var request in transport.SubscribeRequests.ToArray())
        {
            foreach (var filter in request.TopicFilters)
            {
                topics.Add(filter.Topic);
            }
        }

        return string.Join(',', topics);
    }

    /// <summary>Waits until a condition is true.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns>A task that completes when the condition is true.</returns>
    internal static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(OperationTimeout);
        using var timer = new PeriodicTimer(PollingInterval);
        while (!condition())
        {
            _ = await timer.WaitForNextTickAsync(timeout.Token);
        }
    }

    /// <summary>Creates a completion source that never runs continuations inline.</summary>
    /// <returns>The completion source.</returns>
    internal static TaskCompletionSource CreateSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
