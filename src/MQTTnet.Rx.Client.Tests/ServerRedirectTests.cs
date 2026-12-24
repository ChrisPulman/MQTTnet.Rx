// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that clients report and follow MQTT 5 server redirects.</summary>
[NotInParallel]
public sealed class ServerRedirectTests
{
    /// <summary>The first byte of a DISCONNECT packet.</summary>
    private const byte DisconnectHeader = 0xE0;

    /// <summary>The identifier of the server reference property.</summary>
    private const byte ServerReferenceProperty = 0x1C;

    /// <summary>The bits of a length byte that hold a part of the length.</summary>
    private const int LengthDigit = 128;

    /// <summary>The configured server.</summary>
    private const string Original = "scripted-broker";

    /// <summary>The other server.</summary>
    private const string Other = "other-broker";

    /// <summary>The number of attempts in a redirect test.</summary>
    private const int Attempts = 3;

    /// <summary>A temporary redirect is used once, and a permanent one until the client stops.</summary>
    /// <param name="resultCode">The refusal.</param>
    /// <param name="expected">The servers of the attempts.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(MqttClientConnectResultCode.UseAnotherServer, $"{Original},{Other},{Original}")]
    [Arguments(MqttClientConnectResultCode.ServerMoved, $"{Original},{Other},{Other}")]
    [Arguments(MqttClientConnectResultCode.ServerBusy, $"{Original},{Original},{Original}")]
    public async Task RefusedConnection_FollowsTheRedirectAsync(MqttClientConnectResultCode resultCode, string expected)
    {
        using var transport = new ScriptedMqttClient();
        var hosts = new ConcurrentQueue<string>();
        transport.ConnectHandler = (options, _) =>
        {
            hosts.Enqueue(GetHost(options));
            return transport.ConnectCount == 1
                ? Task.FromResult(new MqttClientConnectResult { ResultCode = resultCode, ServerReference = Other })
                : Task.FromException<MqttClientConnectResult>(new MqttCommunicationException("scripted outage"));
        };

        await ConnectAsync(transport, Support.CreateOptions(static options => options.ServerRedirectHandler = Follow), () => hosts.Count >= Attempts);

        await Assert.That(string.Join(',', hosts.ToArray()[..Attempts])).IsEqualTo(expected);
    }

    /// <summary>The first redirect is followed at once, and further ones wait to prevent a fast loop.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RedirectLoop_WaitsBetweenAttemptsAsync()
    {
        var delay = TimeSpan.FromHours(1);
        var timeProvider = new RecordingTimeProvider();
        using var transport = new ScriptedMqttClient
        {
            ConnectHandler = static (_, _) =>
                Task.FromResult(new MqttClientConnectResult { ResultCode = MqttClientConnectResultCode.UseAnotherServer, ServerReference = Other }),
        };

        await ConnectAsync(
            transport,
            Support.CreateOptions(options =>
            {
                options.AutoReconnectDelay = delay;
                options.TimeProvider = timeProvider;
                options.ServerRedirectHandler = Follow;
            }),
            () => transport.ConnectCount > Attempts);

        // Two of these attempts follow a delay, because the second attempt follows the first redirect at once.
        await Assert.That(timeProvider.GetDelays()).StartsWith($"{delay},");
        await Assert.That(transport.ConnectCount).IsGreaterThan(Attempts);
    }

    /// <summary>A redirect is ignored without a handler, and when the handler rejects it or fails.</summary>
    /// <param name="kind">The kind of handler.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("missing")]
    [Arguments("rejecting")]
    [Arguments("failing")]
    public async Task IgnoredRedirect_KeepsTheServerAsync(string kind)
    {
        using var transport = new ScriptedMqttClient();
        var hosts = new ConcurrentQueue<string>();
        transport.ConnectHandler = (options, _) =>
        {
            hosts.Enqueue(GetHost(options));
            return Task.FromResult(new MqttClientConnectResult { ResultCode = MqttClientConnectResultCode.ServerMoved, ServerReference = Other });
        };

        await ConnectAsync(
            transport,
            Support.CreateOptions(options => options.ServerRedirectHandler = kind switch
            {
                "rejecting" => static (_, _) => null,
                "failing" => static (_, _) => throw new InvalidOperationException("scripted handler failure"),
                _ => null,
            }),
            () => hosts.Count >= Attempts);

        await Assert.That(string.Join(',', hosts.ToArray()[..Attempts])).IsEqualTo($"{Original},{Original},{Original}");
    }

    /// <summary>A redirect that closes the connection is used once more when the first attempt could not start.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ClosedConnection_FollowsTheRedirectAsync()
    {
        using var transport = new ScriptedMqttClient();
        var hosts = new ConcurrentQueue<string>();
        transport.ConnectHandler = (options, _) =>
        {
            hosts.Enqueue(GetHost(options));
            return Task.FromResult(new MqttClientConnectResult());
        };

        using var client = Support.CreateClient(transport);
        await client.StartAsync(Support.CreateOptions(static options => options.ServerRedirectHandler = Follow));
        await Support.WaitUntilAsync(() => client.IsConnected);
        var rejectedAttempts = 0;
        transport.BeforeConnect = () =>
        {
            rejectedAttempts++;
            transport.BeforeConnect = null;
            throw new InvalidOperationException("scripted pending disconnection");
        };
        await transport.RaiseInspectPacketAsync(CreateDisconnectPacket(MqttDisconnectReasonCode.UseAnotherServer, Other));
        transport.SetConnected(false);
        await Support.WaitUntilAsync(() => hosts.Count == 1 + 1 && client.IsConnected);
        transport.SetConnected(false);
        await Support.WaitUntilAsync(() => hosts.Count == Attempts && client.IsConnected);
        await client.StopAsync();

        await Assert.That(string.Join(',', hosts)).IsEqualTo($"{Original},{Other},{Original}");
        await Assert.That(rejectedAttempts).IsEqualTo(1);
    }

    /// <summary>A real server can move a connected resilient client to another server.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ResilientClient_MovesToTheServerInADisconnectPacketAsync()
    {
        const string clientId = "redirected-client";
        await using var firstBroker = await LiveMqttBroker.StartAsync();
        await using var secondBroker = await LiveMqttBroker.StartAsync();
        var moved = Support.CreateSignal();
        secondBroker.Server.ClientConnectedAsync += _ => CompleteAsync(moved);
        var connected = Support.CreateSignal();
        firstBroker.Server.ClientConnectedAsync += _ => CompleteAsync(connected);
        using var client = Support.CreateClient(new MqttClientFactory().CreateMqttClient());
        var redirects = new ConcurrentQueue<MqttServerRedirect>();
        using var classic = client.ServerRedirects().Subscribe(redirects.Enqueue);
        using var asynchronous = client.ObserveServerRedirects().ToObservable().Subscribe(redirects.Enqueue);

        await client.StartAsync(new ResilientMqttClientOptionsBuilder()
            .WithClientOptions(CreateLiveOptions(clientId, firstBroker.Port))
            .WithAutoReconnectDelay(TimeSpan.FromMilliseconds(1))
            .WithServerRedirect(static (redirect, current) => CreateLiveOptions(current.ClientId, IPEndPoint.Parse(redirect.ServerReference!).Port))
            .Build());
        await connected.Task.WaitAsync(Support.OperationTimeout);
        await Support.WaitUntilAsync(() => client.IsConnected);
        await firstBroker.Server.DisconnectClientAsync(
            clientId,
            new() { ReasonCode = MqttDisconnectReasonCode.ServerMoved, ServerReference = $"127.0.0.1:{secondBroker.Port}" });
        await moved.Task.WaitAsync(Support.OperationTimeout);
        await Support.WaitUntilAsync(() => redirects.Count >= 1 + 1);
        await client.StopAsync();

        var expected = new MqttServerRedirect($"127.0.0.1:{secondBroker.Port}", true);
        await Assert.That(string.Join(',', redirects)).IsEqualTo($"{expected},{expected}");
    }

    /// <summary>The redirect stream reports refused connections and ignores every other end of a connection.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ServerRedirects_ReportsOnlyRedirectsAsync()
    {
        using var client = new ScriptedMqttClient();
        var redirects = new List<MqttServerRedirect>();
        using (client.ServerRedirects().Subscribe(redirects.Add))
        {
            await client.RaiseDisconnectedAsync();
            await client.RaiseRefusedAsync(new() { ResultCode = MqttClientConnectResultCode.NotAuthorized });
            await client.RaiseRefusedAsync(new() { ResultCode = MqttClientConnectResultCode.UseAnotherServer });
            await client.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Outbound, CreateDisconnectPacket(MqttDisconnectReasonCode.ServerMoved, Other).Buffer));
            await client.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Inbound, [DisconnectHeader, 0]));
            await client.RaiseInspectPacketAsync(new(MqttPacketFlowDirection.Inbound, [DisconnectHeader - (1 << 4), 0, 0]));
            await client.RaiseInspectPacketAsync(CreateDisconnectPacket(MqttDisconnectReasonCode.ServerShuttingDown, Other));
            await client.RaiseDisconnectedAsync();
            await client.RaiseInspectPacketAsync(CreateDisconnectPacket(MqttDisconnectReasonCode.ServerMoved, new('x', LengthDigit)));
            await Assert.That(redirects.Count).IsEqualTo(1);
            await client.RaiseDisconnectedAsync();
            await client.RaiseDisconnectedAsync();
        }

        await client.RaiseRefusedAsync(new() { ResultCode = MqttClientConnectResultCode.UseAnotherServer });

        await Assert.That(string.Join(',', redirects)).IsEqualTo($"{new MqttServerRedirect(null, false)},{new MqttServerRedirect(new('x', LengthDigit), true)}");
    }

    /// <summary>A failed request contains the redirect of the closed connection.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task TryGetServerRedirect_ReadsAFailedRequestAsync()
    {
        var exception = new MqttClientUnexpectedDisconnectReceivedException(new() { ReasonCode = MqttDisconnectReasonCode.UseAnotherServer, ServerReference = Other });
        var otherException = new MqttClientUnexpectedDisconnectReceivedException(new() { ReasonCode = MqttDisconnectReasonCode.ServerBusy });
        var temporary = new MqttServerRedirect(Other, false);

        await Assert.That(exception.TryGetServerRedirect(out var redirect)).IsTrue();
        await Assert.That(redirect).IsEqualTo(temporary);
        await Assert.That(CreateDisconnection(exception).TryGetServerRedirect(out redirect)).IsTrue();
        await Assert.That(redirect).IsEqualTo(temporary);
        await Assert.That(CreateDisconnection(otherException).TryGetServerRedirect(out redirect)).IsFalse();
        await Assert.That(redirect).IsNull();
    }

    /// <summary>Creates the details of a disconnection.</summary>
    /// <param name="exception">The failure.</param>
    /// <returns>The details.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientDisconnectedEventArgs CreateDisconnection(Exception exception) =>
        new(true, null, MqttClientDisconnectReason.UnspecifiedError, null, null, exception);

    /// <summary>Runs a client until a condition is true.</summary>
    /// <param name="transport">The scripted transport.</param>
    /// <param name="options">The options.</param>
    /// <param name="condition">The condition.</param>
    /// <returns>A task that completes when the client stopped.</returns>
    private static async Task ConnectAsync(ScriptedMqttClient transport, ResilientMqttClientOptions options, Func<bool> condition)
    {
        using var client = Support.CreateClient(transport);
        await client.StartAsync(options);
        await Support.WaitUntilAsync(condition);
        await client.StopAsync();
    }

    /// <summary>Completes a signal in an event handler.</summary>
    /// <param name="signal">The signal.</param>
    /// <returns>A completed task.</returns>
    private static Task CompleteAsync(TaskCompletionSource signal)
    {
        _ = signal.TrySetResult();
        return Task.CompletedTask;
    }

    /// <summary>Accepts a redirect.</summary>
    /// <param name="redirect">The redirect.</param>
    /// <param name="current">The current options.</param>
    /// <returns>The options for the other server.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptions Follow(MqttServerRedirect redirect, MqttClientOptions current) =>
        new MqttClientOptionsBuilder().WithClientId(current.ClientId).WithTcpServer(redirect.ServerReference).Build();

    /// <summary>Creates options for a loopback broker.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="port">The port.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientOptions CreateLiveOptions(string clientId, int port) =>
        new MqttClientOptionsBuilder().WithClientId(clientId).WithProtocolVersion(MqttProtocolVersion.V500).WithTcpServer("127.0.0.1", port).Build();

    /// <summary>Gets the host of client options.</summary>
    /// <param name="options">The options.</param>
    /// <returns>The host.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string GetHost(MqttClientOptions options) => ((DnsEndPoint)((MqttClientTcpOptions)options.ChannelOptions).RemoteEndpoint).Host;

    /// <summary>Creates a received DISCONNECT packet.</summary>
    /// <param name="reasonCode">The reason code.</param>
    /// <param name="serverReference">The other server.</param>
    /// <returns>The inspected packet.</returns>
    private static InspectMqttPacketEventArgs CreateDisconnectPacket(MqttDisconnectReasonCode reasonCode, string serverReference)
    {
        var reference = Encoding.UTF8.GetBytes(serverReference);
        List<byte> properties = [ServerReferenceProperty, 0, (byte)reference.Length, .. reference];
        List<byte> body = [(byte)reasonCode, .. GetLengthBytes(properties.Count), .. properties];
        return new(MqttPacketFlowDirection.Inbound, [DisconnectHeader, .. GetLengthBytes(body.Count), .. body]);
    }

    /// <summary>Encodes a length.</summary>
    /// <param name="length">The length, which is smaller than 16384.</param>
    /// <returns>One or two bytes.</returns>
    private static byte[] GetLengthBytes(int length) => length < LengthDigit
        ? [(byte)length]
        : [(byte)((length % LengthDigit) + LengthDigit), (byte)(length / LengthDigit)];
}
