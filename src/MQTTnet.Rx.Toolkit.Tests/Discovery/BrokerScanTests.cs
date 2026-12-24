// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Discovery;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Discovery;

/// <summary>Verifies the check of ports against servers on this computer.</summary>
public sealed class BrokerScanTests
{
    /// <summary>Ends a test that waits too long.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The address of the servers.</summary>
    private const string Host = "127.0.0.1";

    /// <summary>Checks that a broker is recognized without credentials.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task BrokerIsRecognizedAsync(CancellationToken cancellationToken)
    {
        using var clients = new Recording<string>();
        await using var broker = await LoopbackBroker.StartAsync(server => server.ValidatingConnectionAsync += args =>
        {
            clients.Add($"{args.UserName}{args.Password}");
            return Task.CompletedTask;
        });
        var result = await CheckAsync(broker.Port, ProbeTransport.Tcp, cancellationToken);
        await Assert.That(result.Broker).IsEqualTo(new(Host, broker.Port, ProbeTransport.Tcp, string.Empty, "Port scan", "MQTT 5. Accepts clients without a login."));
        await Assert.That(clients.Items).IsEquivalentTo([string.Empty]);
    }

    /// <summary>Checks a broker that requires a login.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RequiredLoginIsShownAsync(CancellationToken cancellationToken)
    {
        await using var broker = await LoopbackBroker.StartAsync(static server => server.ValidatingConnectionAsync += static args =>
        {
            args.ReasonCode = MqttConnectReasonCode.NotAuthorized;
            return Task.CompletedTask;
        });
        var result = await CheckAsync(broker.Port, ProbeTransport.Tcp, cancellationToken);
        await Assert.That(result.Broker!.Detail).IsEqualTo("MQTT 5. Refuses clients without a login (NotAuthorized).");
    }

    /// <summary>Checks a broker without MQTT 5.</summary>
    /// <param name="answers">The two answers to CONNECT with four bytes each in hexadecimal digits.</param>
    /// <param name="expected">The findings, or null when the port is no broker.</param>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("2002000120020000", "MQTT 3.1.1. Accepts clients without a login.")]
    [Arguments("2002000120020001", null)]
    [Arguments("4854545048545450", null)]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task OldBrokerIsAskedAgainAsync(string answers, string? expected, CancellationToken cancellationToken)
    {
        const int connections = 3;
        const int answerLength = 4;
        var bytes = Convert.FromHexString(answers);
        await using var listener = new LoopbackListener([], bytes[..answerLength], bytes[answerLength..]);
        var result = await CheckAsync(listener.Port, ProbeTransport.Tcp, cancellationToken);
        await Assert.That(result.IsOpen).IsTrue();
        await Assert.That(result.Broker?.Detail).IsEqualTo(expected);
        await Assert.That(listener.ConnectionCount).IsEqualTo(connections);
    }

    /// <summary>Checks a closed port.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ClosedPortIsNoBrokerAsync(CancellationToken cancellationToken) =>
        await Assert.That(await CheckAsync(LoopbackBroker.FindPort(), ProbeTransport.Tcp, cancellationToken)).IsEqualTo(new(false, null));

    /// <summary>Checks brokers behind TLS and a WebSocket.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task OtherTransportsAreRecognizedAsync(CancellationToken cancellationToken)
    {
        using var certificate = TestCertificates.CreateServer(null);
        using var secure = await TlsLoopbackBroker.StartAsync(certificate);
        var secured = await CheckAsync(secure.Port, ProbeTransport.Tls, cancellationToken);
        await Assert.That(secured.Broker!.Detail).IsEqualTo("MQTT 5. Accepts clients without a login. Certificate CN=localhost.");
        await using var broker = await LoopbackBroker.StartAsync(static _ => { });
        await using var gateway = new WebSocketGateway(broker.Port);
        var tunneled = await CheckAsync(gateway.Port, ProbeTransport.WebSocket, cancellationToken);
        await Assert.That(tunneled.Broker!.Detail).IsEqualTo("MQTT 5. Accepts clients without a login.");
    }

    /// <summary>Checks that a cancelled check is no result.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CancelledCheckHasNoResultAsync()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.That(() => CheckAsync(1, ProbeTransport.Tcp, cancellation.Token)).Throws<OperationCanceledException>();
    }

    /// <summary>Checks that a scan starts one check at a time and finishes all of them.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task ChecksArePacedAsync(CancellationToken cancellationToken)
    {
        const int first = 1883;
        const int second = 8883;
        List<ProbePort> ports = [new(first, ProbeTransport.Tcp), new(second, ProbeTransport.Tls)];
        string[] expected = ["a:1883", "a:8883", "b:1883", "b:8883"];
        var clock = new ManualTimeProvider();
        var checks = new ConcurrentQueue<string>();
        using var started = new SemaphoreSlim(0);
        using var scanner = new BrokerScanner(
            (host, port, unused) =>
            {
                checks.Enqueue($"{host}:{port.Port}");
                _ = started.Release();
                return Task.FromResult(new ProbeResult(true, null));
            },
            clock);
        var progress = new ScanProgress(expected.Length);
        var scanning = scanner.RunAsync(["a", "b"], ports, result => Report(progress, result), cancellationToken);
        for (var count = 1; count <= expected.Length; count++)
        {
            await clock.WaitForTimerAsync(BrokerScanner.Pace, cancellationToken);
            await Assert.That(checks).Count().IsEqualTo(count - 1);
            clock.Advance(BrokerScanner.Pace);
            await started.WaitAsync(cancellationToken);
        }

        await scanning;
        await Assert.That(checks).IsEquivalentTo(expected);
        await Assert.That(progress.ToString()).IsEqualTo("Checked 4 of 4 ports. Brokers: 0. Other open ports: 4.");
    }

    /// <summary>Checks a port.</summary>
    /// <param name="port">The port.</param>
    /// <param name="transport">The transport.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>The result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<ProbeResult> CheckAsync(int port, ProbeTransport transport, CancellationToken cancellationToken) =>
        new BrokerIdentifier(TimeProvider.System).CheckAsync(Host, new(port, transport), cancellationToken);

    /// <summary>Counts a result, which can arrive on several threads.</summary>
    /// <param name="progress">The counters.</param>
    /// <param name="result">The result.</param>
    private static void Report(ScanProgress progress, ProbeResult result)
    {
        lock (progress)
        {
            progress.Add(result);
        }
    }
}
