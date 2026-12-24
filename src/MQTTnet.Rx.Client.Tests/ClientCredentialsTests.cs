// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies renewable credentials and the options that MQTTnet's builder does not cover.</summary>
public sealed class ClientCredentialsTests
{
    /// <summary>The host name used for options.</summary>
    private const string HostName = "hub.example";

    /// <summary>The device used for options.</summary>
    private const string DeviceId = "device-1";

    /// <summary>The fixed token used for options.</summary>
    private const string SasToken = "token";

    /// <summary>The smaller buffer size.</summary>
    private const int InitialSize = 1024;

    /// <summary>The larger buffer size.</summary>
    private const int MaximumSize = 4096;

    /// <summary>The number of connections.</summary>
    private const int Connections = 2;

    /// <summary>Verifies that each connection gets new credentials from one call.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task EachConnectionGetsNewCredentialsAsync()
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        List<string> credentials = [];
        broker.Server.ValidatingConnectionAsync += args =>
        {
            credentials.Add($"{args.UserName}:{args.Password}");
            args.ReasonCode = MqttConnectReasonCode.Success;
            return Task.CompletedTask;
        };
        using var client = new MqttClientFactory().CreateMqttClient();
        var calls = 0;
        var options = new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", broker.Port)
            .WithUserCredentials(_ =>
            {
                calls++;
                return ($"user-{calls}", Encoding.UTF8.GetBytes($"token-{calls}"));
            }).Build();

        for (var connection = 0; connection < Connections; connection++)
        {
            _ = await client.ConnectAsync(options);
            await ServerTestSupport.DisconnectAsync(broker.Server, client);
        }

        await Assert.That(credentials).IsEquivalentTo(["user-1:token-1", "user-2:token-2"]);
        await Assert.That(calls).IsEqualTo(Connections);
    }

    /// <summary>Verifies that providers on one thread do not mix their credentials.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ProvidersKeepTheirCredentialsApartAsync()
    {
        var options = new MqttClientOptions();
        byte[] firstPassword = [1];
        byte[] secondPassword = [1, 1];
        var first = new DelegateMqttClientCredentialsProvider(_ => ("first", firstPassword));
        var second = new DelegateMqttClientCredentialsProvider(_ => ("second", secondPassword));

        var firstName = first.GetUserName(options);
        var secondName = second.GetUserName(options);
        var firstResult = first.GetPassword(options);
        var secondResult = second.GetPassword(options);

        await Assert.That(firstName).IsEqualTo("first");
        await Assert.That(secondName).IsEqualTo("second");
        await Assert.That(firstResult).IsSameReferenceAs(firstPassword);
        await Assert.That(secondResult).IsSameReferenceAs(secondPassword);
    }

    /// <summary>Verifies that an Azure IoT Hub connection asks for a new token.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task AzureIotHubRenewsItsTokenAsync()
    {
        var tokens = new Queue<string>(["token-1", "token-2"]);
        var options = new MqttClientOptionsBuilder().ForAzureIotHub(HostName, DeviceId, tokens.Dequeue).Build();
        var fixedOptions = new MqttClientOptionsBuilder().ForAzureIotHub(HostName, DeviceId, SasToken).Build();

        var firstPassword = Encoding.UTF8.GetString(options.Credentials.GetPassword(options));
        var userName = options.Credentials.GetUserName(options);
        var secondPassword = Encoding.UTF8.GetString(options.Credentials.GetPassword(options));

        await Assert.That(userName).IsEqualTo(fixedOptions.Credentials.GetUserName(fixedOptions));
        await Assert.That(firstPassword).IsEqualTo("token-1");
        await Assert.That(secondPassword).IsEqualTo("token-2");
        await Assert.That(options.ClientId).IsEqualTo(DeviceId);
        await Assert.That(options.ChannelOptions.TlsOptions.UseTls).IsTrue();

        await Assert.That(static () => new MqttClientOptionsBuilder().ForAzureIotHub(HostName, DeviceId, (Func<string>)null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Verifies that the WebSocket settings are applied with the address.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task WebSocketSettingsAreAppliedAsync()
    {
        const string Address = "wss://broker.example/mqtt";
        var builder = new MqttClientOptionsBuilder();

        var channel = (MqttClientWebSocketOptions)builder
            .WithWebSocketUri(Address, static socket => socket.WithSubProtocols(["mqttv5.0"])).Build().ChannelOptions;

        await Assert.That(channel.Uri).IsEqualTo(Address);
        await Assert.That(channel.SubProtocols).Contains("mqttv5.0");
        await Assert.That(() => builder.WithWebSocketUri(null!, static _ => { })).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithWebSocketUri(Address, null!)).Throws<ArgumentNullException>();
        await Assert.That(() => builder.WithUserCredentials(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Verifies the options that are set after the build.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task BuiltOptionsCanBeChangedAsync()
    {
        var options = new MqttClientOptionsBuilder().WithTcpServer(HostName).Build();

        await Assert.That(options.WithFeatureValidation(false).WithWriterBuffer(InitialSize, MaximumSize)).IsSameReferenceAs(options);

        await Assert.That(options.ValidateFeatures).IsFalse();
        await Assert.That(options.WriterBufferSize).IsEqualTo(InitialSize);
        await Assert.That(options.WriterBufferSizeMax).IsEqualTo(MaximumSize);
        await Assert.That(() => options.WithWriterBuffer(0, MaximumSize)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => options.WithWriterBuffer(InitialSize, InitialSize - 1)).Throws<ArgumentOutOfRangeException>();
    }
}
