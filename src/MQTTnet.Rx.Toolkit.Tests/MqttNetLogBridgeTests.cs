// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net.Sockets;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Packets;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies how messages of MQTTnet reach the log.</summary>
public sealed class MqttNetLogBridgeTests
{
    /// <summary>The source of the log entries.</summary>
    private const string Name = "MQTTnet client";

    /// <summary>The MQTTnet component that writes the messages.</summary>
    private const string Component = "MqttClient";

    /// <summary>A text that must not reach the log.</summary>
    private const string Secret = "tk-secret-7419";

    /// <summary>The time limit of a test with a real broker.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Checks which messages each level writes.</summary>
    /// <param name="level">The selected level.</param>
    /// <param name="expected">The levels of the written entries.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(nameof(LibraryLogLevel.Verbose), "Trace Info Warning Error")]
    [Arguments(nameof(LibraryLogLevel.Information), "Info Warning Error")]
    [Arguments(nameof(LibraryLogLevel.Warning), "Warning Error")]
    [Arguments(nameof(LibraryLogLevel.Error), "Error")]
    [Arguments(nameof(LibraryLogLevel.Off), "")]
    public async Task LevelSelectsMessagesAsync(string level, string expected)
    {
        using var outputs = new SessionOutputs(new ManualTimeProvider());
        await Assert.That(outputs.LibraryLogLevel).IsEqualTo(LibraryLogLevel.Warning);
        outputs.LibraryLogLevel = Enum.Parse<LibraryLogLevel>(level);
        var logs = new ConcurrentQueue<MqttLogEntry>();
        using var subscription = outputs.Log.SubscribePrimitives(logs.Enqueue);
        var bridge = new MqttNetLogBridge(outputs, Name);
        await Assert.That(bridge.IsEnabled).IsEqualTo(level != nameof(LibraryLogLevel.Off));
        foreach (var value in Enum.GetValues<MqttNetLogLevel>())
        {
            bridge.Publish(value, Component, "Connected", null, null);
        }

        List<string> written = [];
        foreach (var entry in logs)
        {
            await Assert.That(entry.Source).IsEqualTo(Name);
            await Assert.That(entry.Message).IsEqualTo("MqttClient: Connected");
            await Assert.That(entry.Detail).IsNull();
            written.Add(entry.Level.ToString());
        }

        await Assert.That(string.Join(' ', written)).IsEqualTo(expected);
    }

    /// <summary>Checks that values are inserted and that a message with invalid placeholders is kept.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MessagesAreFormattedAsync()
    {
        const int length = 12;
        await Assert.That(Write("Sent {0} bytes to '{1}'", [length, "broker"]).Message).IsEqualTo("MqttClient: Sent 12 bytes to 'broker'");
        await Assert.That(Write("Refused {1}", [length]).Message).IsEqualTo("MqttClient: Refused {1}");
        await Assert.That(Write("Refused {payload}", []).Message).IsEqualTo("MqttClient: Refused {payload}");
        await Assert.That(Write("Value {0}", [null!]).Message).IsEqualTo("MqttClient: Value ");
    }

    /// <summary>Checks that credentials in packets and addresses are removed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CredentialsAreRemovedAsync()
    {
        var connect = Write("Sent {0}", [new MqttConnectPacket { ClientId = "gauge", Username = Secret, Password = [1] }]);
        await Assert.That(connect.Message).Contains("[ClientId=gauge] [Username=***] [Password=***]");
        var address = new MqttClientWebSocketOptions { Uri = $"wss://user:{Secret}@broker.example:8084/mqtt?token={Secret}" };
        await Assert.That(Write("Trying to connect with '{0}'", [address]).Message).IsEqualTo("MqttClient: Trying to connect with 'wss://broker.example:8084/mqtt'");
        address.Uri = Secret;
        await Assert.That(Write("Trying to connect with '{0}'", [address]).Message).IsEqualTo("MqttClient: Trying to connect with 'an invalid address'");
    }

    /// <summary>Checks that late messages of a closed session are ignored.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ClosedSessionIgnoresMessagesAsync()
    {
        var outputs = new SessionOutputs(new ManualTimeProvider());
        var bridge = new MqttNetLogBridge(outputs, Name);
        outputs.Dispose();
        await Assert.That(() => bridge.Publish(MqttNetLogLevel.Error, Component, "Late", null, new InvalidOperationException("late"))).ThrowsNothing();
    }

    /// <summary>Checks that the client and the embedded broker write their messages without credentials.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SessionRecordsMqttNetMessagesAsync()
    {
        using var timeout = new CancellationTokenSource(Limit);
        var logs = new ConcurrentQueue<MqttLogEntry>();
        await using var service = new MqttToolkitSessionService { LibraryLogLevel = LibraryLogLevel.Verbose };
        using var subscription = service.Log.SubscribePrimitives(logs.Enqueue);
        var port = LoopbackBroker.FindPort();
        await service.StartEmbeddedServerAsync(new(port, BrokerBindScope.Loopback, null), timeout.Token);
        var options = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", port).WithClientId("gauge").WithCredentials(Secret, Secret).Build();
        await service.ConnectAsync(new(options, null), timeout.Token);
        await service.DisconnectAsync(timeout.Token);
        await service.StopEmbeddedServerAsync(timeout.Token);
        var text = string.Join('\n', logs);
        await Assert.That(text).Contains(">>> Connect: [ClientId=gauge] [Username=***] [Password=***]");
        await Assert.That(text).Contains("<<< Connect: [ClientId=gauge] [Username=***] [Password=***]");
        await Assert.That(text).Contains("Source = MQTTnet broker, Message = MqttServer: Stopped");
        await Assert.That(text).DoesNotContain(Secret);
    }

    /// <summary>Checks that a failed connection is recorded with the exception text at the default level.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailedConnectionIsRecordedAsync()
    {
        using var timeout = new CancellationTokenSource(Limit);
        var logs = new ConcurrentQueue<MqttLogEntry>();
        await using var service = new MqttToolkitSessionService();
        await Assert.That(service.LibraryLogLevel).IsEqualTo(LibraryLogLevel.Warning);
        using var subscription = service.Log.SubscribePrimitives(logs.Enqueue);
        var options = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", LoopbackBroker.FindPort()).Build();
        await Assert.That(() => service.ConnectAsync(new(options, null), timeout.Token)).Throws<Exception>();
        MqttLogEntry? found = null;
        foreach (var entry in logs)
        {
            found = entry.Source == Name ? entry : found;
        }

        await Assert.That(found).IsNotNull();
        await Assert.That(found!.Level).IsEqualTo(ToolkitLogLevel.Error);
        await Assert.That(found.Message).StartsWith("MqttClient: Error while connecting with server: ");
        await Assert.That(found.Message).EndsWith(new SocketException((int)SocketError.ConnectionRefused).Message);
        await Assert.That(found.Detail).Contains("SocketException");
    }

    /// <summary>Writes one message through the bridge.</summary>
    /// <param name="message">The message.</param>
    /// <param name="parameters">The values.</param>
    /// <returns>The log entry.</returns>
    /// <exception cref="InvalidOperationException">No entry was written.</exception>
    private static MqttLogEntry Write(string message, object[] parameters)
    {
        using var outputs = new SessionOutputs(new ManualTimeProvider());
        var logs = new ConcurrentQueue<MqttLogEntry>();
        using var subscription = outputs.Log.SubscribePrimitives(logs.Enqueue);
        new MqttNetLogBridge(outputs, Name).Publish(MqttNetLogLevel.Error, Component, message, parameters, null);
        return logs.TryDequeue(out var entry) ? entry : throw new InvalidOperationException("No log entry was written.");
    }
}
