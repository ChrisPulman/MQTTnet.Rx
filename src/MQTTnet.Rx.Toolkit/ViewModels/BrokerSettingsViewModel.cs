// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Server;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Stores the settings of the embedded broker entered by the user. The port is part of the connection settings.</summary>
internal sealed partial class BrokerSettingsViewModel : ViewModelBase
{
    /// <summary>The registered port of MQTT over TLS.</summary>
    private const int DefaultTlsPort = 8883;

    /// <summary>The initial time between two publications of the system topics.</summary>
    private const int DefaultSystemTopicSeconds = 10;

    /// <summary>Stores whether other computers can connect.</summary>
    [Reactive]
    private bool _allowNetworkAccess;

    /// <summary>Stores the password of the certificate file.</summary>
    [Reactive]
    private string _certificatePassword = string.Empty;

    /// <summary>Stores the path of the certificate file.</summary>
    [Reactive]
    private string _certificatePath = string.Empty;

    /// <summary>Stores whether the broker announces that it accepts no retained messages.</summary>
    [Reactive]
    private bool _isRetainUnavailable;

    /// <summary>Stores the announced maximum packet size.</summary>
    [Reactive]
    private decimal? _maximumPacketSize;

    /// <summary>Stores the announced maximum quality of service.</summary>
    [Reactive]
    private MqttQualityOfServiceLevel _maximumQualityOfService = MqttQualityOfServiceLevel.ExactlyOnce;

    /// <summary>Stores the number of messages that can wait for one client.</summary>
    [Reactive]
    private int _maxPendingMessages = BrokerSettings.DefaultMaxPendingMessages;

    /// <summary>Stores the message that is discarded when too many messages wait.</summary>
    [Reactive]
    private MqttPendingMessagesOverflowStrategy _overflowStrategy;

    /// <summary>Stores the required password.</summary>
    [Reactive]
    private string _password = string.Empty;

    /// <summary>Stores whether sessions stay when their client disconnects.</summary>
    [Reactive]
    private bool _persistentSessions;

    /// <summary>Stores whether the broker publishes the system topics.</summary>
    [Reactive]
    private bool _publishSystemTopics;

    /// <summary>Stores the announced receive maximum.</summary>
    [Reactive]
    private decimal? _receiveMaximum;

    /// <summary>Stores whether the broker accepts only encrypted connections.</summary>
    [Reactive]
    private bool _requireTls;

    /// <summary>Stores the path of the file that keeps retained messages.</summary>
    [Reactive]
    private string _retainedMessageFile = string.Empty;

    /// <summary>Stores the keep-alive period that replaces the period of the clients.</summary>
    [Reactive]
    private decimal? _serverKeepAliveSeconds;

    /// <summary>Stores the time between two publications of the system topics.</summary>
    [Reactive]
    private int _systemTopicSeconds = DefaultSystemTopicSeconds;

    /// <summary>Stores the port of the encrypted endpoint.</summary>
    [Reactive]
    private int _tlsPort = DefaultTlsPort;

    /// <summary>Stores the announced number of topic aliases.</summary>
    [Reactive]
    private decimal? _topicAliasMaximum;

    /// <summary>Stores the required user name.</summary>
    [Reactive]
    private string _userName = string.Empty;

    /// <summary>Stores whether the broker has an encrypted endpoint.</summary>
    [Reactive]
    private bool _useTls;

    /// <summary>Stores the warning about an endpoint that other computers can reach.</summary>
    [Reactive]
    private string? _warning;

    /// <summary>Initializes a new instance of the <see cref="BrokerSettingsViewModel"/> class.</summary>
    internal BrokerSettingsViewModel() => PropertyChanged += (_, _) => Warning = CreateOptions(0).GetExposureWarning();

    /// <summary>Gets the choices for messages that find a full queue.</summary>
    public IReadOnlyList<MqttPendingMessagesOverflowStrategy> OverflowStrategies { get; } = Enum.GetValues<MqttPendingMessagesOverflowStrategy>();

    /// <summary>Gets the choices for the announced quality of service.</summary>
    public IReadOnlyList<MqttQualityOfServiceLevel> QualityOfServiceLevels { get; } = Enum.GetValues<MqttQualityOfServiceLevel>();

    /// <summary>Creates the broker options.</summary>
    /// <param name="port">The port of the unencrypted endpoint.</param>
    /// <returns>The options.</returns>
    internal EmbeddedBrokerOptions CreateOptions(int port) => new(port, AllowNetworkAccess ? BrokerBindScope.AllInterfaces : BrokerBindScope.Loopback, null)
    {
        Settings = new()
        {
            Capabilities = new()
            {
                MaximumPacketSize = (uint?)MaximumPacketSize,
                MaximumQualityOfServiceLevel = MaximumQualityOfService == MqttQualityOfServiceLevel.ExactlyOnce ? null : MaximumQualityOfService,
                ReceiveMaximum = (ushort?)ReceiveMaximum,
                RetainAvailable = IsRetainUnavailable ? false : null,
                ServerKeepAlive = (ushort?)ServerKeepAliveSeconds,
                TopicAliasMaximum = (ushort?)TopicAliasMaximum,
            },
            Credentials = UserName.Length + Password.Length == 0 ? null : new(UserName, Password),
            MaxPendingMessages = MaxPendingMessages,
            OverflowStrategy = OverflowStrategy,
            PersistentSessions = PersistentSessions,
            RetainedMessageFile = string.IsNullOrWhiteSpace(RetainedMessageFile) ? null : RetainedMessageFile.Trim(),
            SystemTopicInterval = PublishSystemTopics ? TimeSpan.FromSeconds(SystemTopicSeconds) : null,
            Tls = UseTls ? new(TlsPort, CertificatePath.Trim(), CertificatePassword, RequireTls) : null,
        },
    };
}
