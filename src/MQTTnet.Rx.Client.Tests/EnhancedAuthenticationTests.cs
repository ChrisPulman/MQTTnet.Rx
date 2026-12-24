// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using MQTTnet.Adapter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using MQTTnet.Server;
using NSubstitute;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies delegate and observable operations for MQTT 5 enhanced authentication.</summary>
public sealed class EnhancedAuthenticationTests
{
    /// <summary>The name of the authentication method.</summary>
    private const string Method = "CHALLENGE";

    /// <summary>The number of operations in the test without a reason.</summary>
    private const int Calls = 2;

    /// <summary>The reason of the repeated authentication.</summary>
    private const string Reason = "token expired";

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies a delegate answers the challenges of a broker.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task HandlerAnswersBrokerChallengesAsync(bool asynchronous)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var answers = new List<string>();
        broker.Server.ValidatingConnectionAsync += async args =>
        {
            await Assert.That(args.AuthenticationMethod).IsEqualTo(Method);
            answers.Add(Encoding.UTF8.GetString(args.AuthenticationData));
            var first = await args.ExchangeEnhancedAuthenticationAsync(new() { AuthenticationData = "first"u8.ToArray() }, args.CancellationToken);
            answers.Add(Encoding.UTF8.GetString(first.AuthenticationData));
            var second = await args.ExchangeEnhancedAuthenticationAsync(new() { AuthenticationData = "second"u8.ToArray() }, args.CancellationToken);
            answers.Add($"{Encoding.UTF8.GetString(second.AuthenticationData)} {second.ReasonString}");
        };
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer("127.0.0.1", broker.Port)
            .WithProtocolVersion(MQTTnet.Formatter.MqttProtocolVersion.V500)
            .WithEnhancedAuthentication(
                Method,
                "hello"u8.ToArray(),
                async (args, cancellationToken) =>
                {
                    byte[] answer = [.. args.AuthenticationData, .. "-answer"u8];
                    _ = await (asynchronous ? args.ObserveSend(answer).ToObservable() : args.Send(answer)).FirstAsync(Timeout);
                    var next = await (asynchronous ? args.ObserveReceive().ToObservable() : args.Receive()).FirstAsync(Timeout).WaitAsync(cancellationToken);
                    var final = new SendMqttEnhancedAuthenticationDataOptions { Data = [.. next.AuthenticationData, .. "-answer"u8], ReasonString = "last" };
                    _ = await (asynchronous ? args.ObserveSend(final).ToObservable() : args.Send(final)).FirstAsync(Timeout);
                })
            .Build();

        var result = await broker.BridgeClient.ConnectAsync(options);

        await Assert.That(result.ResultCode).IsEqualTo(MqttClientConnectResultCode.Success);
        await Assert.That(string.Join('|', answers)).IsEqualTo("hello|first-answer|second-answer last");
    }

    /// <summary>Verifies the delegate receives the token of the connection attempt.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task HandlerReceivesConnectionTokenAsync()
    {
        using var connection = new CancellationTokenSource();
        var token = CancellationToken.None;
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer("127.0.0.1")
            .WithEnhancedAuthenticationHandler((_, cancellationToken) =>
            {
                token = cancellationToken;
                return Task.CompletedTask;
            })
            .Build();
        var args = new MqttEnhancedAuthenticationEventArgs(new MqttAuthPacket(), Substitute.For<IMqttChannelAdapter>(), connection.Token);
        await options.EnhancedAuthenticationHandler.HandleEnhancedAuthenticationAsync(args);

        await Assert.That(token).IsEqualTo(connection.Token);
        await Assert.That(options.AuthenticationMethod).IsNull();
        await Assert.That(() => options.EnhancedAuthenticationHandler.HandleEnhancedAuthenticationAsync(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Verifies the end of the connection attempt cancels a wait for the broker.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ReceiveStopsWithConnectionAttemptAsync()
    {
        using var connection = new CancellationTokenSource();
        var adapter = Substitute.For<IMqttChannelAdapter>();
        _ = adapter.ReceivePacketAsync(Arg.Any<CancellationToken>()).Returns(static async call =>
        {
            await Task.Delay(System.Threading.Timeout.Infinite, call.Arg<CancellationToken>());
            return (MqttPacket)MqttPingReqPacket.Instance;
        });
        var args = new MqttEnhancedAuthenticationEventArgs(new MqttAuthPacket(), adapter, connection.Token);
        var received = args.Receive().FirstAsync(Timeout);
        await connection.CancelAsync();

        await Assert.That(async () => await received).Throws<OperationCanceledException>();
    }

    /// <summary>Verifies a client can authenticate again on an existing connection.</summary>
    /// <param name="surface">The way to call the operation.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(ClientSurface.Client)]
    [Arguments(ClientSurface.AsyncClient)]
    [Arguments(ClientSurface.Sequence)]
    [Arguments(ClientSurface.AsyncSequence)]
    public async Task ReauthenticateSendsReauthenticationAsync(ClientSurface surface)
    {
        var client = Substitute.For<IMqttClient>();
        var sent = new List<MqttEnhancedAuthenticationExchangeData>();
        _ = client.SendEnhancedAuthenticationExchangeDataAsync(Arg.Do<MqttEnhancedAuthenticationExchangeData>(sent.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        byte[] data = [1];
        _ = await (surface switch
        {
            ClientSurface.Client => client.Reauthenticate(data, Reason),
            ClientSurface.AsyncClient => client.ObserveReauthenticate(data, Reason).ToObservable(),
            ClientSurface.Sequence => Signal.Emit(client).Reauthenticate(data, Reason),
            _ => Signal.Emit(client).ToSignal().Reauthenticate(data, Reason).ToObservable(),
        }).FirstAsync(Timeout);

        await Assert.That(sent[0].ReasonCode).IsEqualTo(MqttAuthenticateReasonCode.ReAuthenticate);
        await Assert.That(sent[0].AuthenticationData).IsSameReferenceAs(data);
        await Assert.That(sent[0].ReasonString).IsEqualTo(Reason);
    }

    /// <summary>Verifies the reason of a repeated authentication is optional.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ReauthenticateOmitsReasonAsync()
    {
        var client = Substitute.For<IMqttClient>();
        _ = await client.Reauthenticate(null).FirstAsync(Timeout);
        _ = await client.ObserveReauthenticate(null).FirstAsync(Timeout);

        await client.Received(Calls).SendEnhancedAuthenticationExchangeDataAsync(
            Arg.Is<MqttEnhancedAuthenticationExchangeData>(static data => data.ReasonString == null && data.AuthenticationData == null),
            Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies missing arguments are rejected.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectsMissingArgumentsAsync()
    {
        var builder = new MqttClientOptionsBuilder();
        var args = new MqttEnhancedAuthenticationEventArgs(new MqttAuthPacket(), Substitute.For<IMqttChannelAdapter>(), CancellationToken.None);
        const Func<MqttEnhancedAuthenticationEventArgs, CancellationToken, Task>? missing = null;

        await Assert.That(() => builder.WithEnhancedAuthenticationHandler(missing!)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithEnhancedAuthentication(string.Empty, null, static (_, _) => Task.CompletedTask)).Throws<ArgumentException>();
        await Assert.That(() => args.Send((SendMqttEnhancedAuthenticationDataOptions)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => args.ObserveSend((SendMqttEnhancedAuthenticationDataOptions)null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => ((MqttEnhancedAuthenticationEventArgs)null!).Receive()).Throws<ArgumentNullException>();
        await Assert.That(static () => ((MqttEnhancedAuthenticationEventArgs)null!).ObserveReceive()).Throws<ArgumentNullException>();
    }
}
