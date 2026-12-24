// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using MQTTnet.Implementations;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Tests a connection step by step, from the host name to a message that returns from the broker. Later steps are skipped after a failure.</summary>
/// <param name="options">The client options, which this test changes for its temporary client.</param>
/// <param name="topic">The test topic, or an empty string to test without messages.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="report">Receives each step when it has finished. It runs on a thread pool thread.</param>
internal sealed class ConnectionDiagnostics(MqttClientOptions options, string topic, TimeProvider timeProvider, Action<DiagnosticStep> report)
{
    /// <summary>The part of the timeout that one connection attempt can use.</summary>
    private const int AttemptShare = 2;

    /// <summary>Stores the endpoint.</summary>
    private readonly DiagnosticTarget _target = DiagnosticTarget.From(options);

    /// <summary>Tracks whether a step has failed.</summary>
    private bool _hasFailed;

    /// <summary>Gets a value indicating whether the settings check the issuer or the thumbprint of the server certificate.</summary>
    internal bool ChecksTrust { get; init; } = true;

    /// <summary>Gets the function that finds the addresses of a host name.</summary>
    internal Func<string, CancellationToken, Task<IPAddress[]>> Resolve { get; init; } = Dns.GetHostAddressesAsync;

    /// <summary>Runs all steps.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>The asynchronous test.</returns>
    /// <exception cref="OperationCanceledException">The test was cancelled.</exception>
    internal async Task RunAsync(CancellationToken cancellationToken)
    {
        // An address that does not answer must not use up the time in which another one can connect.
        using (var network = new NetworkProbe(_target, options.Timeout / AttemptShare, timeProvider, Resolve))
        {
            await RunStepAsync(DiagnosticStage.Dns, network.ResolveAsync, cancellationToken).ConfigureAwait(false);
            await RunStepAsync(DiagnosticStage.Tcp, network.ConnectAsync, cancellationToken).ConfigureAwait(false);
            await RunStepAsync(DiagnosticStage.Tls, token => CheckTlsAsync(network, token), cancellationToken).ConfigureAwait(false);
        }

        await RunStepAsync(DiagnosticStage.WebSocket, CheckWebSocketAsync, cancellationToken).ConfigureAwait(false);
        await using var temporary = new TemporaryClient(options);
        var mqtt = new MqttProbe(temporary.Client, temporary.Options, topic);
        await RunStepAsync(DiagnosticStage.Connect, mqtt.ConnectAsync, cancellationToken).ConfigureAwait(false);
        await RunStepAsync(DiagnosticStage.Subscribe, mqtt.SubscribeAsync, cancellationToken).ConfigureAwait(false);
        await RunStepAsync(DiagnosticStage.Publish, mqtt.PublishAsync, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Checks the server certificate on the open connection.</summary>
    /// <param name="network">The open connection.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The findings.</returns>
    private async Task<DiagnosticResult> CheckTlsAsync(NetworkProbe network, CancellationToken cancellationToken)
    {
        if (_target.Tls is null)
        {
            return DiagnosticResult.Skipped("The connection is not encrypted.");
        }

        return _target.IsProxied
            ? DiagnosticResult.Skipped("The connection uses a proxy, so the WebSocket step checks the certificate.")
            : await new TlsProbe(_target, options.ChannelOptions, ChecksTrust, timeProvider)
                .RunAsync(new NetworkStream(network.Connection!), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Upgrades a connection to a WebSocket.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The findings.</returns>
    private async Task<DiagnosticResult> CheckWebSocketAsync(CancellationToken cancellationToken)
    {
        if (options.ChannelOptions is not MqttClientWebSocketOptions webSocket)
        {
            return DiagnosticResult.Skipped("The connection uses TCP directly.");
        }

        using var channel = new MqttWebSocketChannel(webSocket);
        await channel.ConnectAsync(cancellationToken).ConfigureAwait(false);
        return DiagnosticResult.Passed($"{_target.Address} accepts WebSocket connections.");
    }

    /// <summary>Runs one step within the timeout of the client options.</summary>
    /// <param name="stage">The step.</param>
    /// <param name="step">Runs the step.</param>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>The asynchronous step.</returns>
    private async Task RunStepAsync(DiagnosticStage stage, Func<CancellationToken, Task<DiagnosticResult>> step, CancellationToken cancellationToken)
    {
        if (_hasFailed)
        {
            report(new(stage, TimeSpan.Zero, DiagnosticResult.Skipped("An earlier step failed.")));
            return;
        }

        DiagnosticResult result;
        var start = timeProvider.GetTimestamp();
        try
        {
            result = await OperationDeadline.RunAsync(DiagnosticStep.GetName(stage), options.Timeout, timeProvider, step, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            result = DiagnosticResult.Failed(DiagnosticFailure.Describe(exception), DiagnosticFailure.FindHint(stage, exception));
        }

        _hasFailed = result.Outcome == DiagnosticOutcome.Failed;
        report(new(stage, timeProvider.GetElapsedTime(start), result));
    }
}
