// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Extensions.Rpc;
using MQTTnet.Rx.Extensions.TopicTemplate;
using MQTTnet.Rx.Server;
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ClientCreate = MQTTnet.Rx.Client.Create;
using ServerCreate = MQTTnet.Rx.Server.Create;

namespace MQTTnet.Rx.Engineering;

/// <summary>Runs the main MQTTnet.Rx scenarios in one process.</summary>
internal static class AotSmokeTest
{
    /// <summary>The topic used by the publish and subscribe scenario.</summary>
    private const string Topic = "smoke/value";

    /// <summary>The longest time that one step may take.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    /// <summary>Runs every scenario and reports its result.</summary>
    /// <param name="output">Receives the progress messages.</param>
    /// <returns>A task that completes when every scenario passed.</returns>
    internal static async Task RunAsync(TextWriter output)
    {
        await output.WriteLineAsync($"Dynamic code supported: {RuntimeFeature.IsDynamicCodeSupported}").ConfigureAwait(false);
        var port = GetAvailablePort();
        var started = CreateSource<MqttServer>();
        using var broker = ServerCreate.MqttServer(options => options.WithLoopbackEndpoint(port).Build())
            .Subscribe(session => started.TrySetResult(session.Server), error => started.TrySetException(error));
        var server = await started.Task.WaitAsync(Timeout).ConfigureAwait(false);
        await output.WriteLineAsync("Server: started").ConfigureAwait(false);
        await VerifySubscriptionAsync(server, port, output).ConfigureAwait(false);
        await VerifyTemplateAndRemoteCallAsync(port, output).ConfigureAwait(false);
        await VerifyStorageAsync(output).ConfigureAwait(false);
    }

    /// <summary>Receives an injected message through a topic subscription.</summary>
    /// <param name="server">The running broker.</param>
    /// <param name="port">The broker port.</param>
    /// <param name="output">Receives the progress messages.</param>
    /// <returns>A task that completes when the message arrived.</returns>
    private static async Task VerifySubscriptionAsync(MqttServer server, int port, TextWriter output)
    {
        var subscribed = CreateSource<string>();
        var received = CreateSource<string>();
        using var requests = server.ClientSubscribedTopic().Subscribe(request => subscribed.TrySetResult(request.TopicFilter.Topic));
        using var messages = ClientCreate.MqttClient()
            .WithClientOptions(options => options.WithTcpServer("127.0.0.1", port))
            .SubscribeToTopic("smoke/#")
            .Subscribe(
                message => received.TrySetResult(message.ApplicationMessage.ConvertPayloadToString()),
                error => received.TrySetException(error));
        _ = await subscribed.Task.WaitAsync(Timeout).ConfigureAwait(false);
        var published = new MqttApplicationMessageBuilder().WithTopic(Topic).WithPayload("native").Build();
        await server.InjectApplicationMessage(new(published)).ConfigureAwait(false);
        await ExpectAsync("Client subscription", await received.Task.WaitAsync(Timeout).ConfigureAwait(false), "native", output).ConfigureAwait(false);
    }

    /// <summary>Reads topic parameters from a templated topic and answers a remote procedure call.</summary>
    /// <param name="port">The broker port.</param>
    /// <param name="output">Receives the progress messages.</param>
    /// <returns>A task that completes when the template matched and the call returned.</returns>
    private static async Task VerifyTemplateAndRemoteCallAsync(int port, TextWriter output)
    {
        using var client = new MqttClientFactory().CreateMqttClient();
        _ = await client.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", port).Build()).ConfigureAwait(false);

        var parameter = CreateSource<string>();
        var template = "devices/{device}/state".TopicTemplate();
        using var parameters = client.ApplicationMessageReceived()
            .SelectTopicTemplateParameters(template)
            .Subscribe(values => parameter.TrySetResult(values["device"]));
        _ = await client.SubscribeAsync("devices/+/state").ConfigureAwait(false);
        _ = await client.PublishStringAsync("devices/pump/state", "on").ConfigureAwait(false);
        await ExpectAsync("Topic template", await parameter.Task.WaitAsync(Timeout).ConfigureAwait(false), "pump", output).ConfigureAwait(false);

        _ = await client.SubscribeAsync("MQTTnet.RPC/+/echo").ConfigureAwait(false);
        using var responder = client.ApplicationMessageReceived()
            .WhereTopicTemplate("MQTTnet.RPC/{call}/echo".TopicTemplate())
            .SelectMany(request => client.Publish(message => message
                .WithTopic($"{request.ApplicationMessage.Topic}/response")
                .WithPayload(request.ApplicationMessage.Payload)))
            .Subscribe();
        var answer = CreateSource<string>();
        using var rpc = client.CreateRpcClient();
        using var call = rpc.ExecuteString(Timeout, "echo", "ping")
            .Subscribe(value => answer.TrySetResult(value), error => answer.TrySetException(error));
        await ExpectAsync("Remote procedure call", await answer.Task.WaitAsync(Timeout).ConfigureAwait(false), "ping", output).ConfigureAwait(false);
    }

    /// <summary>Saves and restores the message queue of a resilient client and the retained messages of a broker.</summary>
    /// <param name="output">Receives the progress messages.</param>
    /// <returns>A task that completes when both files returned their message.</returns>
    private static async Task VerifyStorageAsync(TextWriter output)
    {
        var directory = Directory.CreateTempSubdirectory("mqttnet-rx-smoke-");
        try
        {
            var message = new MqttApplicationMessageBuilder().WithTopic(Topic).WithPayload("stored").WithUserProperty("unit", "bar"u8.ToArray()).Build();
            var queueFile = Path.Combine(directory.FullName, "queue.json");
            await new FileResilientMqttClientStorage(queueFile).SaveQueuedMessagesAsync([new() { ApplicationMessage = message }]).ConfigureAwait(false);
            var queue = await new FileResilientMqttClientStorage(queueFile).LoadQueuedMessagesAsync().ConfigureAwait(false);
            await ExpectAsync("Queue storage", queue[0].ApplicationMessage?.ConvertPayloadToString(), "stored", output).ConfigureAwait(false);

            var retainedFile = Path.Combine(directory.FullName, "retained.json");
            await new FileMqttRetainedMessageStore(retainedFile).SaveAsync([message], CancellationToken.None).ConfigureAwait(false);
            var retained = await new FileMqttRetainedMessageStore(retainedFile).LoadAsync(CancellationToken.None).ConfigureAwait(false);
            await ExpectAsync("Retained-message storage", retained[0].UserProperties[0].Name, "unit", output).ConfigureAwait(false);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>Compares a result with the expected text and reports it.</summary>
    /// <param name="scenario">The name of the scenario.</param>
    /// <param name="actual">The result.</param>
    /// <param name="expected">The expected text.</param>
    /// <param name="output">Receives the progress messages.</param>
    /// <returns>A task that completes when the result is reported.</returns>
    /// <exception cref="ScriptException">The result is different.</exception>
    private static Task ExpectAsync(string scenario, string? actual, string expected, TextWriter output) =>
        actual == expected
            ? output.WriteLineAsync($"{scenario}: passed")
            : throw new ScriptException($"{scenario}: expected '{expected}', but got '{actual}'.");

    /// <summary>Creates a completion source whose continuations never run on the MQTT threads.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <returns>The completion source.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static TaskCompletionSource<T> CreateSource<T>() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Finds a loopback port that is free now.</summary>
    /// <returns>The port number.</returns>
    private static int GetAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
