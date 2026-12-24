// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Tests.Diagnostics;

/// <summary>Verifies the connection test against servers on this computer.</summary>
public sealed class ConnectionDiagnosticsTests
{
    /// <summary>Ends a test that waits too long.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The host name used by the tests.</summary>
    private const string Host = "localhost";

    /// <summary>The outcome of a step that was not needed.</summary>
    private const string Skipped = "Skipped";

    /// <summary>The test topic.</summary>
    private const string Topic = "test/diagnostics";

    /// <summary>The number of steps.</summary>
    private const int StepCount = 7;

    /// <summary>Checks that every step passes and leaves another client alone.</summary>
    /// <param name="version">The MQTT version.</param>
    /// <param name="expected">A part of the CONNECT findings.</param>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(MqttProtocolVersion.V500, "Accepted with MQTT 5.")]
    [Arguments(MqttProtocolVersion.V311, "does not announce the limits")]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task WorkingBrokerPassesAsync(MqttProtocolVersion version, string expected, CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        using var other = new MqttClientFactory().CreateMqttClient();
        _ = await other.ConnectAsync(broker.CreateOptions().Build(), cancellationToken);
        var options = CreateOptions(broker.Port).WithProtocolVersion(version).WithWillTopic("will").WithWillPayload("gone").Build();
        var steps = await RunAsync(options, Topic, cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Dns].Detail).IsEqualTo($"{Host}: 127.0.0.1");
        await Assert.That(steps[(int)DiagnosticStage.Tcp].Detail).Contains("127.0.0.1: connected in ");
        await Assert.That(steps[(int)DiagnosticStage.Tls].OutcomeText).IsEqualTo(Skipped);
        await Assert.That(steps[(int)DiagnosticStage.WebSocket].OutcomeText).IsEqualTo(Skipped);
        await Assert.That(steps[(int)DiagnosticStage.Connect].Detail).Contains(expected);
        await Assert.That(steps[(int)DiagnosticStage.Subscribe].Detail).IsEqualTo($"The broker accepted '{Topic}'.");
        await Assert.That(steps[(int)DiagnosticStage.Publish].Detail).IsEqualTo($"A message with AtLeastOnce returned from '{Topic}'.");
        await Assert.That(CountFailures(steps)).IsEqualTo(0);
        await Assert.That(options.WillTopic).IsNull();
        await Assert.That(other.IsConnected).IsTrue();
    }

    /// <summary>Checks that messages are tested only with a topic.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task MissingTopicSkipsMessagesAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        var steps = await RunAsync(CreateOptions(broker.Port).Build(), string.Empty, cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Connect].IsPassed).IsTrue();
        await Assert.That(steps[(int)DiagnosticStage.Subscribe].Detail).IsEqualTo("Enter a test topic to test messages.");
        await Assert.That(steps[(int)DiagnosticStage.Publish].Detail).IsEqualTo("Enter a test topic to test messages.");
    }

    /// <summary>Checks that announced restrictions are shown and respected.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RestrictionsAreShownAsync(CancellationToken cancellationToken)
    {
        // CONNACK with maximum quality of service 0, a packet limit of 64 KiB and without retained messages, wildcards and shared subscriptions.
        byte[] answer = [0x20, 0x10, 0x00, 0x00, 0x0D, 0x24, 0x00, 0x25, 0x00, 0x27, 0x00, 0x01, 0x00, 0x00, 0x28, 0x00, 0x2A, 0x00];
        await using var listener = new LoopbackListener(answer);
        var steps = await RunAsync(CreateOptions(listener.Port).Build(), string.Empty, cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Connect].Detail).IsEqualTo(
            "Accepted with MQTT 5. Limits: AtMostOnce, 65535 unacknowledged messages, 0 topic aliases, packets up to 64 KiB. "
            + "Not available: retained messages, wildcard subscriptions, shared subscriptions.");
    }

    /// <summary>Checks that a broker without MQTT 5 is explained.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task OldBrokerIsExplainedAsync(CancellationToken cancellationToken)
    {
        await using var listener = new LoopbackListener([0x20, 0x02, 0x00, 0x01]);
        var steps = await RunAsync(CreateOptions(listener.Port).Build(), string.Empty, cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Connect].Detail)
            .IsEqualTo("The broker refused the connection: UnsupportedProtocolVersion (select another MQTT version).");
    }

    /// <summary>Checks that a refused connection, subscription or message is explained and ends the test.</summary>
    /// <param name="stage">The refused step.</param>
    /// <param name="expected">A part of the findings.</param>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments((int)DiagnosticStage.Connect, "The broker refused the connection: BadUserNameOrPassword")]
    [Arguments((int)DiagnosticStage.Subscribe, $"The broker refused '{Topic}': NotAuthorized")]
    [Arguments((int)DiagnosticStage.Publish, "The broker refused the message: NotAuthorized")]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RefusalIsExplainedAsync(int stage, string expected, CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(server => Refuse(server, (DiagnosticStage)stage));
        var steps = await RunAsync(CreateOptions(broker.Port).Build(), Topic, cancellationToken);
        await Assert.That(steps[stage].Detail).StartsWith(expected);
        await Assert.That(steps[stage].HasHint).IsTrue();
        await Assert.That(CountFailures(steps)).IsEqualTo(1);
        for (var index = stage + 1; index < StepCount; index++)
        {
            await Assert.That(steps[index].Detail).IsEqualTo("An earlier step failed.");
        }
    }

    /// <summary>Checks that a silently dropped message ends in a timeout with a hint.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task DroppedMessageTimesOutAsync(CancellationToken cancellationToken)
    {
        var dropped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var broker = await LoopbackBroker.StartAsync(server => server.InterceptingPublishAsync += args =>
        {
            args.ProcessPublish = false;
            _ = dropped.TrySetResult();
            return Task.CompletedTask;
        });
        var clock = new ManualTimeProvider();
        var options = CreateOptions(broker.Port).Build();
        var running = RunAsync(options, Topic, clock, cancellationToken);
        await dropped.Task.WaitAsync(cancellationToken);
        clock.Advance(options.Timeout);
        var step = (await running)[(int)DiagnosticStage.Publish];
        await Assert.That(step.Detail).StartsWith("PUBLISH round trip timed out after ");
        await Assert.That(step.Hint).Contains("do not report a refused message");
    }

    /// <summary>Checks that a port without a listener fails at TCP.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ClosedPortFailsAtTcpAsync(CancellationToken cancellationToken)
    {
        var options = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", LoopbackBroker.FindPort()).Build();
        var steps = await RunAsync(options, Topic, cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Dns].Detail).IsEqualTo("127.0.0.1 is an IP address.");
        await Assert.That(steps[(int)DiagnosticStage.Tcp].Hint).Contains("no program accepts connections");
        await Assert.That(steps[^1].OutcomeText).IsEqualTo(Skipped);
    }

    /// <summary>Checks that one bad address of a host leads to a warning.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task BadAddressLeadsToWarningAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        List<DiagnosticStep> steps = [];
        IPAddress[] addresses = [IPAddress.Parse("127.0.0.2"), IPAddress.Loopback, IPAddress.Loopback];
        await new ConnectionDiagnostics(CreateOptions(broker.Port).Build(), Topic, TimeProvider.System, steps.Add) { Resolve = (_, _) => Task.FromResult(addresses) }
            .RunAsync(cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Tcp].IsWarning).IsTrue();
        await Assert.That(steps[(int)DiagnosticStage.Tcp].Hint).Contains("Not every address");
        await Assert.That(steps[(int)DiagnosticStage.Publish].IsPassed).IsTrue();
    }

    /// <summary>Checks that an address family without addresses is explained.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task MissingAddressFamilyIsExplainedAsync(CancellationToken cancellationToken)
    {
        const int port = 1883;
        List<DiagnosticStep> steps = [];
        var options = new MqttClientOptionsBuilder().WithTcpServer(Host, port, AddressFamily.InterNetwork).Build();
        await new ConnectionDiagnostics(options, Topic, TimeProvider.System, steps.Add) { Resolve = static (_, _) => Task.FromResult<IPAddress[]>([IPAddress.IPv6Loopback]) }
            .RunAsync(cancellationToken);
        await Assert.That(steps[0].Detail).IsEqualTo($"{Host}: ::1. The settings use only InterNetwork.");
        await Assert.That(steps).Count().IsEqualTo(StepCount);
    }

    /// <summary>Checks that a silent DNS server ends in a timeout.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task SilentStepTimesOutAsync(CancellationToken cancellationToken)
    {
        const int port = 1883;
        List<DiagnosticStep> steps = [];
        var clock = new ManualTimeProvider();
        var options = CreateOptions(port).Build();
        var running = new ConnectionDiagnostics(options, Topic, clock, steps.Add) { Resolve = WaitAsync }.RunAsync(cancellationToken);
        await clock.WaitForTimerAsync(options.Timeout, cancellationToken);
        clock.Advance(options.Timeout);
        await running;
        await Assert.That(steps[0].Detail).StartsWith("DNS timed out after ");
        await Assert.That(steps[0].Duration).IsEqualTo(options.Timeout);
    }

    /// <summary>Checks that the test can be cancelled.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CancellationEndsTestAsync()
    {
        const int port = 1883;
        using var cancellation = new CancellationTokenSource();
        List<DiagnosticStep> steps = [];
        var running = new ConnectionDiagnostics(CreateOptions(port).Build(), Topic, TimeProvider.System, steps.Add) { Resolve = WaitAsync }.RunAsync(cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.That(() => running).Throws<OperationCanceledException>();
        await Assert.That(steps).IsEmpty();
    }

    /// <summary>Checks a broker behind a WebSocket server and a wrong path.</summary>
    /// <param name="path">The requested path.</param>
    /// <param name="passes">Whether the path is right.</param>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(WebSocketGateway.WebSocketPath, true)]
    [Arguments("/other", false)]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task WebSocketIsCheckedAsync(string path, bool passes, CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var gateway = new WebSocketGateway(broker.Port);
        var address = $"ws://127.0.0.1:{gateway.Port}{path}";
        var options = new MqttClientOptionsBuilder().WithWebSocketServer(server => server.WithUri(address)).Build();
        var steps = await RunAsync(options, Topic, cancellationToken);
        var step = steps[(int)DiagnosticStage.WebSocket];
        await Assert.That(step.IsPassed).IsEqualTo(passes);
        await Assert.That(step.Detail).Contains(passes ? $"{address} accepts WebSocket connections." : "404");
        await Assert.That(step.Hint).Contains(passes ? string.Empty : "Common broker paths are /mqtt and /ws.");
        await Assert.That(steps[(int)DiagnosticStage.Publish].IsPassed).IsEqualTo(passes);
    }

    /// <summary>Checks that the WebSocket step checks the certificate behind a proxy.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ProxyIsCheckedInsteadOfBrokerAsync(CancellationToken cancellationToken)
    {
        await using var proxy = new LoopbackListener("HTTP/1.1 407 Proxy Authentication Required\r\nContent-Length: 0\r\n\r\n"u8.ToArray());
        var options = new MqttClientOptionsBuilder()
            .WithWebSocketServer(server => server.WithUri("wss://broker.example/mqtt").WithProxyOptions(settings => settings.WithAddress($"http://127.0.0.1:{proxy.Port}")))
            .Build();
        var steps = await RunAsync(options, Topic, cancellationToken);
        await Assert.That(steps[(int)DiagnosticStage.Tls].Detail).Contains("uses a proxy");
        await Assert.That(steps[(int)DiagnosticStage.WebSocket].IsFailed).IsTrue();
        await Assert.That(proxy.ConnectionCount).IsGreaterThan(1);
    }

    /// <summary>Counts the failed steps.</summary>
    /// <param name="steps">The steps.</param>
    /// <returns>The number of failures.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CountFailures(List<DiagnosticStep> steps) => steps.FindAll(static step => step.IsFailed).Count;

    /// <summary>Creates client options for the host name of the tests.</summary>
    /// <param name="port">The port.</param>
    /// <returns>The options builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptionsBuilder CreateOptions(int port) => new MqttClientOptionsBuilder()
        .WithTcpServer(Host, port)
        .WithProtocolVersion(MqttProtocolVersion.V500)
        .WithClientId(TemporaryClient.CreateClientId());

    /// <summary>Makes a broker refuse a step.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="stage">The step.</param>
    private static void Refuse(MqttServer server, DiagnosticStage stage)
    {
        server.ValidatingConnectionAsync += args =>
        {
            args.ReasonCode = stage == DiagnosticStage.Connect ? MqttConnectReasonCode.BadUserNameOrPassword : MqttConnectReasonCode.Success;
            return Task.CompletedTask;
        };
        server.InterceptingSubscriptionAsync += args =>
        {
            args.Response.ReasonCode = stage == DiagnosticStage.Subscribe ? MqttSubscribeReasonCode.NotAuthorized : args.Response.ReasonCode;
            return Task.CompletedTask;
        };
        server.InterceptingPublishAsync += static args =>
        {
            args.Response.ReasonCode = MqttPubAckReasonCode.NotAuthorized;
            return Task.CompletedTask;
        };
    }

    /// <summary>Runs the test with the system clock.</summary>
    /// <param name="options">The client options.</param>
    /// <param name="topic">The test topic.</param>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>The steps.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<List<DiagnosticStep>> RunAsync(MqttClientOptions options, string topic, CancellationToken cancellationToken) =>
        RunAsync(options, topic, TimeProvider.System, cancellationToken);

    /// <summary>Runs the test.</summary>
    /// <param name="options">The client options.</param>
    /// <param name="topic">The test topic.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>The steps.</returns>
    private static async Task<List<DiagnosticStep>> RunAsync(MqttClientOptions options, string topic, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        List<DiagnosticStep> steps = [];
        await new ConnectionDiagnostics(options, topic, timeProvider, steps.Add) { Resolve = static (_, _) => Task.FromResult<IPAddress[]>([IPAddress.Loopback]) }
            .RunAsync(cancellationToken);
        return steps;
    }

    /// <summary>Waits until the caller gives up.</summary>
    /// <param name="host">The host name.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>No result.</returns>
    private static async Task<IPAddress[]> WaitAsync(string host, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return [];
    }
}
