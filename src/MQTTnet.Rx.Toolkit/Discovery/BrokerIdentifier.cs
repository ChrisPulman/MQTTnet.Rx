// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net.Sockets;
using MQTTnet.Formatter;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>
/// Finds out whether a port belongs to an MQTT broker. It sends CONNECT without credentials and disconnects at once, so it neither
/// subscribes nor publishes.
/// </summary>
/// <param name="timeProvider">The clock.</param>
internal sealed class BrokerIdentifier(TimeProvider timeProvider)
{
    /// <summary>The name of this search in the results.</summary>
    internal const string Source = "Port scan";

    /// <summary>Limits the time for opening a connection.</summary>
    private static readonly TimeSpan OpenLimit = TimeSpan.FromSeconds(1);

    /// <summary>Limits the time for the answer to CONNECT.</summary>
    private static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(3);

    /// <summary>Checks a port.</summary>
    /// <param name="host">The host name or address.</param>
    /// <param name="port">The port.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>The result.</returns>
    /// <exception cref="OperationCanceledException">The check was cancelled.</exception>
    internal async Task<ProbeResult> CheckAsync(string host, ProbePort port, CancellationToken cancellationToken)
    {
        if (!await TryAsync(OpenLimit, token => OpenAsync(host, port.Port, token), cancellationToken).ConfigureAwait(false))
        {
            return new(false, null);
        }

        var broker = new DiscoveredBroker(host, port.Port, port.Transport, string.Empty, Source, string.Empty);

        // Some old brokers close the connection when they receive a newer protocol version.
        foreach (var version in new[] { MqttProtocolVersion.V500, MqttProtocolVersion.V311 })
        {
            var detail = await TryAsync(AnswerLimit, token => AskAsync(broker, version, token), cancellationToken).ConfigureAwait(false);
            if (detail is not null)
            {
                return new(true, broker with { Detail = detail });
            }
        }

        return new(true, null);
    }

    /// <summary>Opens and closes a TCP connection.</summary>
    /// <param name="host">The host name or address.</param>
    /// <param name="port">The port.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns><see langword="true"/> when the port is open.</returns>
    private static async Task<bool> OpenAsync(string host, int port, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Sends CONNECT without credentials.</summary>
    /// <param name="broker">The endpoint.</param>
    /// <param name="version">The MQTT version.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The description of the answer, or null when the broker does not support the version.</returns>
    private static async Task<string?> AskAsync(DiscoveredBroker broker, MqttProtocolVersion version, CancellationToken cancellationToken)
    {
        var certificate = string.Empty;
        var builder = new MqttClientOptionsBuilder().WithClientId(TemporaryClient.CreateClientId()).WithProtocolVersion(version).WithTimeout(AnswerLimit);
        _ = broker.IsWebSocket ? builder.WithWebSocketServer(options => options.WithUri(broker.WebSocketUri)) : builder.WithTcpServer(broker.Host, broker.Port);
        if (broker.IsSecure)
        {
            _ = builder.WithTlsOptions(options => options.UseTls().WithCertificateValidationHandler(args =>
            {
                // The certificate is only shown. This connection carries no credentials and no messages.
                certificate = $" Certificate {args.Certificate.Subject}.";
                return true;
            }));
        }

        await using var temporary = new TemporaryClient(builder.Build());
        var result = await temporary.Client.ConnectAsync(temporary.Options, cancellationToken).ConfigureAwait(false);
        var name = version == MqttProtocolVersion.V500 ? "MQTT 5" : "MQTT 3.1.1";
        return MqttReasonDescriber.Normalize(result.ResultCode) switch
        {
            MqttClientConnectResultCode.UnsupportedProtocolVersion => null,
            MqttClientConnectResultCode.Success => $"{name}. Accepts clients without a login.{certificate}",
            _ => $"{name}. Refuses clients without a login ({result.ResultCode}).{certificate}",
        };
    }

    /// <summary>Runs one attempt.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="limit">The longest duration.</param>
    /// <param name="attempt">The attempt.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The result, or the default value after a failure.</returns>
    private async Task<T?> TryAsync<T>(TimeSpan limit, Func<CancellationToken, Task<T>> attempt, CancellationToken cancellationToken)
    {
        try
        {
            return await OperationDeadline.RunAsync("The check", limit, timeProvider, attempt, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return default;
        }
    }
}
