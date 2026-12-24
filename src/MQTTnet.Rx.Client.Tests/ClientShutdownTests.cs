// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using MQTTnet.Server;
using ReactiveUI.Primitives.Async;
using StringChannel = System.Threading.Channels.Channel;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#else
using ReactiveUI.Primitives;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies how a shared client ends its connection.</summary>
public sealed class ClientShutdownTests
{
    /// <summary>The topic of the last will.</summary>
    private const string WillTopic = "shutdown/will";

    /// <summary>The topic of a message sent after the shutdown.</summary>
    private const string SentinelTopic = "shutdown/sentinel";

    /// <summary>The longest time to wait for the broker.</summary>
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Verifies that the broker does not publish the last will after a normal end of the subscription.</summary>
    /// <param name="asynchronous">Whether to use the asynchronous sequence.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task NormalEndDoesNotPublishTheLastWillAsync(bool asynchronous)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var disconnected = new TaskCompletionSource<MqttClientDisconnectType>(TaskCreationOptions.RunContinuationsAsynchronously);
        broker.Server.ClientDisconnectedAsync += args =>
        {
            _ = disconnected.TrySetResult(args.DisconnectType);
            return Task.CompletedTask;
        };
        var received = StringChannel.CreateUnbounded<string>();
        using var watcher = new MqttClientFactory().CreateMqttClient();
        watcher.ApplicationMessageReceivedAsync += args => received.Writer.WriteAsync(args.ApplicationMessage.Topic).AsTask();
        _ = await watcher.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", broker.Port).Build());
        _ = await watcher.SubscribeAsync("shutdown/#");
        var options = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", broker.Port).WithWillTopic(WillTopic).Build();

        // FirstAsync ends the subscription as soon as the connected client arrives.
        _ = asynchronous
            ? await Create.MqttClientSignal().WithClientOptions(options).FirstAsync(OperationTimeout)
            : await Create.MqttClient().WithClientOptions(options).FirstAsync(OperationTimeout);
        var disconnectType = await disconnected.Task.WaitAsync(OperationTimeout);
        _ = await watcher.PublishAsync(new MqttApplicationMessageBuilder().WithTopic(SentinelTopic).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build());

        await Assert.That(await received.Reader.ReadAsync().AsTask().WaitAsync(OperationTimeout)).IsEqualTo(SentinelTopic);
        await Assert.That(disconnectType).IsEqualTo(MqttClientDisconnectType.Clean);
    }
}
