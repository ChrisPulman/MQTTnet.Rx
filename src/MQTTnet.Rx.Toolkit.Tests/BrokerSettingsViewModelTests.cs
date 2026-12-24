// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using MQTTnet.Server;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the editors of the embedded broker.</summary>
public sealed class BrokerSettingsViewModelTests
{
    /// <summary>The port used by the tests.</summary>
    private const int Port = 2883;

    /// <summary>The user name used by the tests.</summary>
    private const string UserName = "operator";

    /// <summary>The password used by the tests.</summary>
    private const string Password = "secret";

    /// <summary>Checks that the first start is the same as without any settings.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task InitialEditorsKeepDefaultsAsync()
    {
        var settings = new BrokerSettingsViewModel();
        await Assert.That(settings.CreateOptions(Port)).IsEqualTo(new(Port, BrokerBindScope.Loopback, null));
        await Assert.That(settings.Warning).IsNull();
        await Assert.That(settings.OverflowStrategies).Contains(settings.OverflowStrategy);
        await Assert.That(settings.QualityOfServiceLevels).Contains(settings.MaximumQualityOfService);
    }

    /// <summary>Checks that every editor changes the options.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EveryEditorIsUsedAsync()
    {
        const int tlsPort = 9883;
        const int pendingMessages = 5;
        const int seconds = 30;
        const ushort receiveMaximum = 7;
        const uint packetSize = uint.MaxValue;
        const ushort keepAlive = 11;
        const ushort aliases = 13;
        var settings = new BrokerSettingsViewModel
        {
            AllowNetworkAccess = true,
            CertificatePassword = Password,
            CertificatePath = " server.pfx ",
            IsRetainUnavailable = true,
            MaximumPacketSize = packetSize,
            MaximumQualityOfService = MqttQualityOfServiceLevel.AtMostOnce,
            MaxPendingMessages = pendingMessages,
            OverflowStrategy = MqttPendingMessagesOverflowStrategy.DropNewMessage,
            Password = Password,
            PersistentSessions = true,
            PublishSystemTopics = true,
            ReceiveMaximum = receiveMaximum,
            RequireTls = true,
            RetainedMessageFile = " retained.json ",
            ServerKeepAliveSeconds = keepAlive,
            SystemTopicSeconds = seconds,
            TlsPort = tlsPort,
            TopicAliasMaximum = aliases,
            UserName = UserName,
            UseTls = true,
        };
        await Assert.That(settings.CreateOptions(Port)).IsEqualTo(new(Port, BrokerBindScope.AllInterfaces, null)
        {
            Settings = new()
            {
                Capabilities = new()
                {
                    MaximumPacketSize = packetSize,
                    MaximumQualityOfServiceLevel = MqttQualityOfServiceLevel.AtMostOnce,
                    ReceiveMaximum = receiveMaximum,
                    RetainAvailable = false,
                    ServerKeepAlive = keepAlive,
                    TopicAliasMaximum = aliases,
                },
                Credentials = new(UserName, Password),
                MaxPendingMessages = pendingMessages,
                OverflowStrategy = MqttPendingMessagesOverflowStrategy.DropNewMessage,
                PersistentSessions = true,
                RetainedMessageFile = "retained.json",
                SystemTopicInterval = TimeSpan.FromSeconds(seconds),
                Tls = new(tlsPort, "server.pfx", Password, true),
            },
        });
    }

    /// <summary>Checks that the warning follows the editors.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task WarningFollowsEditorsAsync()
    {
        var settings = new BrokerSettingsViewModel { AllowNetworkAccess = true };
        await Assert.That(settings.Warning).Contains("without a password");
        settings.UserName = UserName;
        await Assert.That(settings.Warning).Contains("sent unencrypted");
        settings.AllowNetworkAccess = false;
        await Assert.That(settings.Warning).IsNull();
    }

    /// <summary>Checks that both ways to start the broker use the settings and that a failure stays visible until the next start.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BrokerStartsWithSettingsAsync()
    {
        await using var host = new ToolkitModelHost();
        var model = host.Model;
        model.Connection.EmbeddedServerPort = Port;
        model.EmbeddedBroker.Settings.PersistentSessions = true;
        host.Session.OnCall = static (call, _) => call.StartsWith("StartBroker", StringComparison.Ordinal)
            ? Task.FromException(new IOException("port in use"))
            : Task.CompletedTask;
        await model.StartBrokerCommand.Execute().FirstAsync();
        await Assert.That(model.EmbeddedBroker.Failure).IsEqualTo("The broker did not start: port in use");
        await Assert.That(model.Status).IsEqualTo("Start broker failed");
        await Assert.That(model.EmbeddedBroker.Monitor.IsRunning).IsFalse();

        host.Session.OnCall = static (_, _) => Task.CompletedTask;
        await model.StartBrokerCommand.Execute().FirstAsync();
        await Assert.That(model.EmbeddedBroker.Failure).IsNull();
        await Assert.That(host.Session.Broker!.Options).IsEqualTo(new(Port, BrokerBindScope.Loopback, null) { Settings = new() { PersistentSessions = true } });
        await Assert.That(model.EmbeddedBroker.Monitor.IsRunning).IsTrue();
        await Assert.That(model.EmbeddedBroker.Monitor.State).StartsWith("Running on port 2883 (this computer only) since ");

        model.EmbeddedBroker.Settings.PersistentSessions = false;
        model.Connection.StartEmbeddedServer = true;
        await model.ConnectCommand.Execute().FirstAsync();
        await Assert.That(host.Session.Broker!.Options.Settings).IsEqualTo(new());
        await model.StopBrokerCommand.Execute().FirstAsync();
        await Assert.That(model.EmbeddedBroker.Monitor.State).IsEqualTo("Stopped");
        await Assert.That(model.EmbeddedBroker.Monitor.IsRunning).IsFalse();
    }
}
