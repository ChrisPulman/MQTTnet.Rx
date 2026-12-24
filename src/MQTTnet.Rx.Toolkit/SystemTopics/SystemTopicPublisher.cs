// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Server;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.SystemTopics;

/// <summary>
/// Publishes the state of the embedded broker with the topic names of Mosquitto. The messages are not retained. Instead, they are sent at
/// once when a client subscribes to a system topic.
/// </summary>
internal sealed class SystemTopicPublisher : IDisposable
{
    /// <summary>The first level of every system topic.</summary>
    internal const string Root = "$SYS";

    /// <summary>The client identifier of the published messages.</summary>
    internal const string SenderId = "$SYS";

    /// <summary>Repeats the publication.</summary>
    private readonly RefreshLoop _loop;

    /// <summary>Supplies the values.</summary>
    private readonly BrokerMonitor _monitor;

    /// <summary>The broker.</summary>
    private readonly MqttServer _server;

    /// <summary>Stores when the broker started.</summary>
    private readonly long _start;

    /// <summary>Watches the subscriptions.</summary>
    private readonly IDisposable _subscription;

    /// <summary>Measures the uptime.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="SystemTopicPublisher"/> class.</summary>
    /// <param name="server">The broker that is about to start.</param>
    /// <param name="monitor">Supplies the values.</param>
    /// <param name="interval">The time between two publications.</param>
    /// <param name="timeProvider">Provides the timer.</param>
    /// <param name="reportFailure">Receives the failures.</param>
    internal SystemTopicPublisher(
        MqttServer server,
        BrokerMonitor monitor,
        TimeSpan interval,
        TimeProvider timeProvider,
        Action<Exception> reportFailure)
    {
        _server = server;
        _monitor = monitor;
        _timeProvider = timeProvider;
        _start = timeProvider.GetTimestamp();
        _loop = new(timeProvider, interval, PublishAsync, reportFailure);
        _subscription = server.ClientSubscribedTopic().SubscribePrimitives(args =>
        {
            if (args.TopicFilter.Topic.StartsWith(Root, StringComparison.Ordinal))
            {
                _loop.Request();
            }
        });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscription.Dispose();
        _loop.Dispose();
    }

    /// <summary>Creates the system topics.</summary>
    /// <param name="statistics">The load of the broker.</param>
    /// <param name="uptime">The time since the broker started.</param>
    /// <returns>The topics with their payloads.</returns>
    internal static (string Topic, string Payload)[] CreateTopics(BrokerStatistics statistics, TimeSpan uptime)
    {
        var traffic = statistics.Traffic;
        return
        [
            ($"{Root}/broker/version", $"MQTTnet {typeof(MqttServer).Assembly.GetName().Version}"),
            ($"{Root}/broker/uptime", $"{(long)uptime.TotalSeconds} seconds"),
            ($"{Root}/broker/clients/connected", Format(statistics.ConnectedClients)),
            ($"{Root}/broker/clients/disconnected", Format(statistics.Sessions - statistics.ConnectedClients)),
            ($"{Root}/broker/clients/total", Format(statistics.Sessions)),
            ($"{Root}/broker/clients/maximum", Format(statistics.MaximumClients)),
            ($"{Root}/broker/messages/received", Format(traffic.PacketsReceived)),
            ($"{Root}/broker/messages/sent", Format(traffic.PacketsSent)),
            ($"{Root}/broker/publish/messages/received", Format(traffic.MessagesReceived)),
            ($"{Root}/broker/publish/messages/sent", Format(traffic.MessagesSent)),
            ($"{Root}/broker/publish/messages/dropped", Format(statistics.Incidents.MessagesDropped)),
            ($"{Root}/broker/bytes/received", Format(traffic.BytesReceived)),
            ($"{Root}/broker/bytes/sent", Format(traffic.BytesSent)),
            ($"{Root}/broker/subscriptions/count", Format(statistics.Subscriptions)),
            ($"{Root}/broker/retained messages/count", Format(statistics.RetainedMessages)),
        ];
    }

    /// <summary>Formats a count.</summary>
    /// <param name="value">The count.</param>
    /// <returns>The digits.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static string Format(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Publishes all system topics.</summary>
    /// <param name="cancellationToken">Stops the publication.</param>
    /// <returns>The asynchronous operation.</returns>
    private async Task PublishAsync(CancellationToken cancellationToken)
    {
        var statistics = await _monitor.ReadStatisticsAsync().ConfigureAwait(false);
        try
        {
            foreach (var (topic, payload) in CreateTopics(statistics, _timeProvider.GetElapsedTime(_start)))
            {
                var message = new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(payload).Build();
                await _server.InjectApplicationMessage(new(message) { SenderClientId = SenderId }, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (InvalidOperationException)
        {
            // The broker has not started yet or is stopping.
        }
    }
}
