// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Channel;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Security;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Stores the connection settings entered by the user and builds the MQTTnet client options from them.</summary>
internal sealed partial class ConnectionOptionsViewModel : ViewModelBase, IDisposable
{
    /// <summary>The initial MQTT 5 receive maximum.</summary>
    private const ushort DefaultReceiveMaximum = 100;

    /// <summary>The initial MQTT 5 topic alias maximum.</summary>
    private const ushort DefaultTopicAliasMaximum = 32;

    /// <summary>The initial MQTT 5 maximum packet size.</summary>
    private const uint DefaultMaximumPacketSize = 1_048_576;

    /// <summary>The initial TLS application protocol.</summary>
    private const string DefaultApplicationProtocol = "mqtt";

    /// <summary>Stores the default certificate source choices exposed without injected providers.</summary>
    private static readonly ClientCertificateSource[] DefaultClientCertificateSources =
    [
        ClientCertificateSource.None,
        ClientCertificateSource.File,
        ClientCertificateSource.Store,
    ];

    /// <summary>Stores the certificate source choices exposed when an injected provider is registered.</summary>
    private static readonly ClientCertificateSource[] ProviderClientCertificateSources =
    [
        ClientCertificateSource.None,
        ClientCertificateSource.File,
        ClientCertificateSource.Store,
        ClientCertificateSource.Provider,
    ];

    /// <summary>Stores the default certificate validation choices exposed without injected callbacks.</summary>
    private static readonly CertificateValidationMode[] DefaultCertificateValidationModes =
    [
        CertificateValidationMode.System,
        CertificateValidationMode.PinnedThumbprint,
        CertificateValidationMode.AllowAll,
        CertificateValidationMode.RejectAll,
    ];

    /// <summary>Stores the certificate validation choices exposed when an injected callback is registered.</summary>
    private static readonly CertificateValidationMode[] CallbackCertificateValidationModes =
    [
        CertificateValidationMode.System,
        CertificateValidationMode.PinnedThumbprint,
        CertificateValidationMode.AllowAll,
        CertificateValidationMode.RejectAll,
        CertificateValidationMode.Callback,
    ];

    /// <summary>Stores the default certificate selection choices exposed without injected callbacks.</summary>
    private static readonly CertificateSelectionMode[] DefaultCertificateSelectionModes =
    [
        CertificateSelectionMode.Automatic,
        CertificateSelectionMode.First,
        CertificateSelectionMode.Thumbprint,
    ];

    /// <summary>Stores the certificate selection choices exposed when an injected callback is registered.</summary>
    private static readonly CertificateSelectionMode[] CallbackCertificateSelectionModes =
    [
        CertificateSelectionMode.Automatic,
        CertificateSelectionMode.First,
        CertificateSelectionMode.Thumbprint,
        CertificateSelectionMode.Callback,
    ];

    /// <summary>Stores a modern TLS protocol combination not returned by enum value enumeration.</summary>
    private static readonly SslProtocols ModernTlsProtocolCombination = Enum.Parse<SslProtocols>("Tls12, Tls13");

    /// <summary>The delay before the first automatic reconnect.</summary>
    private static readonly TimeSpan FirstReconnectDelay = TimeSpan.FromSeconds(1);

    /// <summary>The longest delay between automatic reconnects.</summary>
    private static readonly TimeSpan LongestReconnectDelay = TimeSpan.FromSeconds(30);

    /// <summary>Stores the certificates loaded for options that this view model owns.</summary>
    private readonly CertificateSet _certificates = new();

    /// <summary>Stores the clock used for certificate searches by time.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Stores the MQTT client identifier.</summary>
    [Reactive]
    private string _clientId = $"mqttnet-rx-toolkit-{Environment.MachineName}";

    /// <summary>Stores the selected MQTT transport mode.</summary>
    [Reactive]
    private MqttTransportMode _transportMode;

    /// <summary>Stores the TCP MQTT host name.</summary>
    [Reactive]
    private string _host = "localhost";

    /// <summary>Stores the TCP MQTT port.</summary>
    [Reactive]
    private int _port = 1883;

    /// <summary>Stores the MQTTnet connection URI.</summary>
    [Reactive]
    private string _connectionUri = "mqtt://localhost:1883";

    /// <summary>Stores the WebSocket MQTT URI.</summary>
    [Reactive]
    private string _webSocketUri = "ws://localhost:8083/mqtt";

    /// <summary>Stores the MQTT protocol version.</summary>
    [Reactive]
    private MqttProtocolVersion _protocolVersion = MqttProtocolVersion.V500;

    /// <summary>Stores the MQTT username.</summary>
    [Reactive]
    private string _username = string.Empty;

    /// <summary>Stores the MQTT password.</summary>
    [Reactive]
    private string _password = string.Empty;

    /// <summary>Stores the encoding of the MQTT binary password field.</summary>
    [Reactive]
    private PayloadFormat _passwordFormat;

    /// <summary>Stores whether empty MQTT credentials should be explicitly included.</summary>
    [Reactive]
    private bool _useCredentials;

    /// <summary>Stores whether the MQTT connection should start a clean session.</summary>
    [Reactive]
    private bool _cleanStart = true;

    /// <summary>Stores MQTT 5 session expiry seconds.</summary>
    [Reactive]
    private uint _sessionExpirySeconds;

    /// <summary>Stores MQTT keep alive seconds.</summary>
    [Reactive]
    private int _keepAliveSeconds = 30;

    /// <summary>Stores MQTT operation timeout seconds.</summary>
    [Reactive]
    private int _timeoutSeconds = 10;

    /// <summary>Stores whether TLS should be enabled.</summary>
    [Reactive]
    private bool _useTls;

    /// <summary>Stores the TLS target host override.</summary>
    [Reactive]
    private string _tlsTargetHost = string.Empty;

    /// <summary>Stores whether untrusted server certificates are allowed.</summary>
    [Reactive]
    private bool _allowUntrustedCertificates;

    /// <summary>Stores whether certificate chain errors are ignored.</summary>
    [Reactive]
    private bool _ignoreCertificateChainErrors;

    /// <summary>Stores whether certificate revocation errors are ignored.</summary>
    [Reactive]
    private bool _ignoreCertificateRevocationErrors;

    /// <summary>Stores whether TLS renegotiation is allowed.</summary>
    [Reactive]
    private bool _allowTlsRenegotiation;

    /// <summary>Stores the allowed TLS protocol versions.</summary>
    [Reactive]
    private SslProtocols _sslProtocols;

    /// <summary>Stores the X509 revocation mode.</summary>
    [Reactive]
    private X509RevocationMode _revocationMode = X509RevocationMode.Online;

    /// <summary>Stores the client certificate PKCS12 path.</summary>
    [Reactive]
    private string _clientCertificatePath = string.Empty;

    /// <summary>Stores the client certificate password.</summary>
    [Reactive]
    private string _clientCertificatePassword = string.Empty;

    /// <summary>Stores how client certificates are loaded.</summary>
    [Reactive]
    private ClientCertificateSource _clientCertificateSource;

    /// <summary>Stores how server certificate validation is handled.</summary>
    [Reactive]
    private CertificateValidationMode _certificateValidationMode;

    /// <summary>Stores how client certificate selection is handled.</summary>
    [Reactive]
    private CertificateSelectionMode _certificateSelectionMode;

    /// <summary>Stores the certificate store name used for client certificates.</summary>
    [Reactive]
    private StoreName _clientCertificateStoreName = StoreName.My;

    /// <summary>Stores the certificate store location used for client certificates.</summary>
    [Reactive]
    private StoreLocation _clientCertificateStoreLocation = StoreLocation.CurrentUser;

    /// <summary>Stores the X509 find type used for store certificate lookup.</summary>
    [Reactive]
    private X509FindType _clientCertificateFindType;

    /// <summary>Stores the X509 find value used for store certificate lookup.</summary>
    [Reactive]
    private string _clientCertificateFindValue = string.Empty;

    /// <summary>Stores whether invalid store certificates can be returned.</summary>
    [Reactive]
    private bool _clientCertificateAllowInvalid;

    /// <summary>Stores the selected client certificate thumbprint.</summary>
    [Reactive]
    private string _selectedClientCertificateThumbprint = string.Empty;

    /// <summary>Stores the pinned server certificate thumbprint.</summary>
    [Reactive]
    private string _pinnedServerCertificateThumbprint = string.Empty;

    /// <summary>Stores semicolon-separated custom trust-chain certificate paths.</summary>
    [Reactive]
    private string _trustChainCertificatePaths = string.Empty;

    /// <summary>Stores TLS application protocols.</summary>
    [Reactive]
    private string _tlsApplicationProtocols = DefaultApplicationProtocol;

    /// <summary>Stores the TLS encryption policy.</summary>
    [Reactive]
    private EncryptionPolicy _encryptionPolicy;

    /// <summary>Stores the MQTT 5 receive maximum.</summary>
    [Reactive]
    private ushort _receiveMaximum = DefaultReceiveMaximum;

    /// <summary>Stores the MQTT 5 topic alias maximum.</summary>
    [Reactive]
    private ushort _topicAliasMaximum = DefaultTopicAliasMaximum;

    /// <summary>Stores the MQTT 5 maximum packet size.</summary>
    [Reactive]
    private uint _maximumPacketSize = DefaultMaximumPacketSize;

    /// <summary>Stores whether problem information should be requested.</summary>
    [Reactive]
    private bool _requestProblemInformation = true;

    /// <summary>Stores whether response information should be requested.</summary>
    [Reactive]
    private bool _requestResponseInformation;

    /// <summary>Stores whether MQTTnet private extensions should be attempted.</summary>
    [Reactive]
    private bool _tryPrivate;

    /// <summary>Stores whether packet fragmentation should be disabled.</summary>
    [Reactive]
    private bool _disablePacketFragmentation;

    /// <summary>Stores whether MQTTnet should validate negotiated feature usage.</summary>
    [Reactive]
    private bool _validateFeatures = true;

    /// <summary>Stores the MQTTnet writer buffer size.</summary>
    [Reactive]
    private int _writerBufferSize = 4096;

    /// <summary>Stores the maximum MQTTnet writer buffer size.</summary>
    [Reactive]
    private int _writerBufferSizeMax = 65_536;

    /// <summary>Stores the enhanced authentication method name.</summary>
    [Reactive]
    private string _enhancedAuthenticationMethod = string.Empty;

    /// <summary>Stores the enhanced authentication data text.</summary>
    [Reactive]
    private string _enhancedAuthenticationData = string.Empty;

    /// <summary>Stores the enhanced authentication data encoding format.</summary>
    [Reactive]
    private PayloadFormat _enhancedAuthenticationDataFormat;

    /// <summary>Stores the enhanced authentication step data text.</summary>
    [Reactive]
    private string _enhancedAuthenticationStepData = string.Empty;

    /// <summary>Stores the enhanced authentication step data encoding format.</summary>
    [Reactive]
    private PayloadFormat _enhancedAuthenticationStepDataFormat;

    /// <summary>Stores the enhanced authentication step reason text.</summary>
    [Reactive]
    private string _enhancedAuthenticationStepReason = string.Empty;

    /// <summary>Stores the enhanced authentication step reason code.</summary>
    [Reactive]
    private MqttAuthenticateReasonCode _enhancedAuthenticationStepReasonCode = MqttAuthenticateReasonCode.ContinueAuthentication;

    /// <summary>Stores the TCP address family.</summary>
    [Reactive]
    private AddressFamily _tcpAddressFamily;

    /// <summary>Stores the TCP protocol type.</summary>
    [Reactive]
    private ProtocolType _tcpProtocolType = ProtocolType.Tcp;

    /// <summary>Stores whether TCP no-delay is enabled.</summary>
    [Reactive]
    private bool _tcpNoDelay = true;

    /// <summary>Stores whether a TCP linger state should be configured.</summary>
    [Reactive]
    private bool _tcpUseLinger;

    /// <summary>Stores whether the configured TCP linger state is enabled.</summary>
    [Reactive]
    private bool _tcpLingerEnabled;

    /// <summary>Stores the configured TCP linger time in seconds.</summary>
    [Reactive]
    private int _tcpLingerTimeSeconds;

    /// <summary>Stores whether dual-mode sockets are enabled.</summary>
    [Reactive]
    private bool _tcpDualMode;

    /// <summary>Stores the local TCP bind address.</summary>
    [Reactive]
    private string _tcpLocalAddress = string.Empty;

    /// <summary>Stores the local TCP bind port.</summary>
    [Reactive]
    private int _tcpLocalPort;

    /// <summary>Stores the TCP socket buffer size.</summary>
    [Reactive]
    private int _tcpBufferSize = 8192;

    /// <summary>Stores the WebSocket keep-alive interval in seconds.</summary>
    [Reactive]
    private int _webSocketKeepAliveSeconds = 30;

    /// <summary>Stores whether WebSocket default credentials should be used.</summary>
    [Reactive]
    private bool _webSocketUseDefaultCredentials;

    /// <summary>Stores the WebSocket credential username.</summary>
    [Reactive]
    private string _webSocketCredentialUsername = string.Empty;

    /// <summary>Stores the WebSocket credential password.</summary>
    [Reactive]
    private string _webSocketCredentialPassword = string.Empty;

    /// <summary>Stores the WebSocket credential domain.</summary>
    [Reactive]
    private string _webSocketCredentialDomain = string.Empty;

    /// <summary>Stores WebSocket subprotocols separated by commas or semicolons.</summary>
    [Reactive]
    private string _webSocketSubProtocols = "mqtt";

    /// <summary>Stores WebSocket request headers in key-colon-value lines.</summary>
    [Reactive]
    private string _webSocketHeaders = string.Empty;

    /// <summary>Stores the WebSocket proxy address.</summary>
    [Reactive]
    private string _webSocketProxyAddress = string.Empty;

    /// <summary>Stores the WebSocket proxy username.</summary>
    [Reactive]
    private string _webSocketProxyUsername = string.Empty;

    /// <summary>Stores the WebSocket proxy password.</summary>
    [Reactive]
    private string _webSocketProxyPassword = string.Empty;

    /// <summary>Stores the WebSocket proxy domain.</summary>
    [Reactive]
    private string _webSocketProxyDomain = string.Empty;

    /// <summary>Stores whether the WebSocket proxy should bypass local addresses.</summary>
    [Reactive]
    private bool _webSocketProxyBypassOnLocal = true;

    /// <summary>Stores whether the WebSocket proxy should use default credentials.</summary>
    [Reactive]
    private bool _webSocketProxyUseDefaultCredentials;

    /// <summary>Stores the WebSocket proxy bypass list.</summary>
    [Reactive]
    private string _webSocketProxyBypassList = string.Empty;

    /// <summary>Stores WebSocket cookies as name=value items.</summary>
    [Reactive]
    private string _webSocketCookies = string.Empty;

    /// <summary>Stores whether WebSocket deflate options are enabled.</summary>
    [Reactive]
    private bool _useWebSocketDeflate;

    /// <summary>Stores WebSocket deflate client maximum window bits.</summary>
    [Reactive]
    private int _webSocketDeflateClientMaxWindowBits = 15;

    /// <summary>Stores WebSocket deflate server maximum window bits.</summary>
    [Reactive]
    private int _webSocketDeflateServerMaxWindowBits = 15;

    /// <summary>Stores whether WebSocket client context takeover is enabled.</summary>
    [Reactive]
    private bool _webSocketDeflateClientContextTakeover = true;

    /// <summary>Stores whether WebSocket server context takeover is enabled.</summary>
    [Reactive]
    private bool _webSocketDeflateServerContextTakeover = true;

    /// <summary>Stores whether the embedded broker should start with the client connection.</summary>
    [Reactive]
    private bool _startEmbeddedServer = true;

    /// <summary>Stores whether a lost connection is restored automatically.</summary>
    [Reactive]
    private bool _reconnectAutomatically = true;

    /// <summary>Stores whether the entered topic filter is requested after each connect.</summary>
    [Reactive]
    private bool _subscribeOnConnect = true;

    /// <summary>Stores the embedded broker TCP port.</summary>
    [Reactive]
    private int _embeddedServerPort = 1883;

    /// <summary>Stores the MQTT will topic.</summary>
    [Reactive]
    private string _willTopic = string.Empty;

    /// <summary>Stores the MQTT will payload text.</summary>
    [Reactive]
    private string _willPayload = string.Empty;

    /// <summary>Stores the MQTT will quality of service.</summary>
    [Reactive]
    private MqttQualityOfServiceLevel _willQualityOfService = MqttQualityOfServiceLevel.AtLeastOnce;

    /// <summary>Stores the MQTT will content type.</summary>
    [Reactive]
    private string _willContentType = "text/plain";

    /// <summary>Stores the MQTT will response topic.</summary>
    [Reactive]
    private string _willResponseTopic = string.Empty;

    /// <summary>Stores the MQTT will correlation data text.</summary>
    [Reactive]
    private string _willCorrelationData = string.Empty;

    /// <summary>Stores the MQTT will correlation data encoding format.</summary>
    [Reactive]
    private PayloadFormat _willCorrelationDataFormat;

    /// <summary>Stores the MQTT will payload encoding format.</summary>
    [Reactive]
    private PayloadFormat _willPayloadFormat;

    /// <summary>Stores the MQTT will message expiry seconds.</summary>
    [Reactive]
    private uint _willMessageExpirySeconds;

    /// <summary>Stores the MQTT will payload format indicator.</summary>
    [Reactive]
    private MqttPayloadFormatIndicator _willPayloadFormatIndicator = MqttPayloadFormatIndicator.CharacterData;

    /// <summary>Stores whether the MQTT will should be retained.</summary>
    [Reactive]
    private bool _willRetain;

    /// <summary>Stores the MQTT will delay seconds.</summary>
    [Reactive]
    private uint _willDelaySeconds;

    /// <summary>Initializes a new instance of the <see cref="ConnectionOptionsViewModel"/> class.</summary>
    public ConnectionOptionsViewModel()
        : this(TimeProvider.System)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ConnectionOptionsViewModel"/> class.</summary>
    /// <param name="timeProvider">The clock used for certificate searches by time.</param>
    internal ConnectionOptionsViewModel(TimeProvider timeProvider) => _timeProvider = timeProvider;

    /// <summary>Gets editable MQTT user properties for the connection.</summary>
    public ObservableCollection<UserPropertyViewModel> UserProperties { get; } = [];

    /// <summary>Gets editable MQTT user properties for the will message.</summary>
    public ObservableCollection<UserPropertyViewModel> WillUserProperties { get; } = [];

    /// <summary>Gets scripted enhanced-authentication exchange steps.</summary>
    public ObservableCollection<EnhancedAuthenticationStepViewModel> EnhancedAuthenticationSteps { get; } = [];

    /// <summary>Gets selectable transport modes.</summary>
    public IReadOnlyList<MqttTransportMode> TransportModes { get; } =
        Enum.GetValues<MqttTransportMode>();

    /// <summary>Gets selectable MQTT protocol versions.</summary>
    public IReadOnlyList<MqttProtocolVersion> ProtocolVersions { get; } =
    [
        MqttProtocolVersion.V500,
        MqttProtocolVersion.V311,
        MqttProtocolVersion.V310,
    ];

    /// <summary>Gets selectable TCP address families.</summary>
    public IReadOnlyList<AddressFamily> AddressFamilies { get; } =
    [
        AddressFamily.Unspecified,
        AddressFamily.InterNetwork,
        AddressFamily.InterNetworkV6,
    ];

    /// <summary>Gets selectable TCP protocol types.</summary>
    public IReadOnlyList<ProtocolType> ProtocolTypes { get; } =
    [
        ProtocolType.Tcp,
    ];

    /// <summary>Gets selectable TLS protocol combinations.</summary>
    public IReadOnlyList<SslProtocols> SslProtocolOptions { get; } =
    [
        SslProtocols.None,
        ModernTlsProtocolCombination,
    ];

    /// <summary>Gets selectable certificate revocation modes.</summary>
    public IReadOnlyList<X509RevocationMode> RevocationModes { get; } =
        Enum.GetValues<X509RevocationMode>();

    /// <summary>Gets selectable TLS encryption policies.</summary>
    public IReadOnlyList<EncryptionPolicy> EncryptionPolicies { get; } =
        Enum.GetValues<EncryptionPolicy>();

    /// <summary>Gets selectable quality of service levels.</summary>
    public IReadOnlyList<MqttQualityOfServiceLevel> QualityOfServiceLevels { get; } =
        Enum.GetValues<MqttQualityOfServiceLevel>();

    /// <summary>Gets selectable payload format indicators.</summary>
    public IReadOnlyList<MqttPayloadFormatIndicator> PayloadFormatIndicators { get; } =
        Enum.GetValues<MqttPayloadFormatIndicator>();

    /// <summary>Gets selectable enhanced-authentication reason codes.</summary>
    public IReadOnlyList<MqttAuthenticateReasonCode> AuthenticationReasonCodes { get; } =
        Enum.GetValues<MqttAuthenticateReasonCode>();

    /// <summary>Gets selectable payload formats.</summary>
    public IReadOnlyList<PayloadFormat> PayloadFormats { get; } =
        Enum.GetValues<PayloadFormat>();

    /// <summary>Gets selectable client certificate sources.</summary>
    public IReadOnlyList<ClientCertificateSource> ClientCertificateSources =>
        ClientCertificateProvider is null ? DefaultClientCertificateSources : ProviderClientCertificateSources;

    /// <summary>Gets selectable certificate validation modes.</summary>
    public IReadOnlyList<CertificateValidationMode> CertificateValidationModes =>
        CertificateValidationHandler is null ? DefaultCertificateValidationModes : CallbackCertificateValidationModes;

    /// <summary>Gets selectable certificate selection modes.</summary>
    public IReadOnlyList<CertificateSelectionMode> CertificateSelectionModes =>
        CertificateSelectionHandler is null ? DefaultCertificateSelectionModes : CallbackCertificateSelectionModes;

    /// <summary>Gets selectable certificate store names.</summary>
    public IReadOnlyList<StoreName> ClientCertificateStoreNames { get; } =
        Enum.GetValues<StoreName>();

    /// <summary>Gets selectable certificate store locations.</summary>
    public IReadOnlyList<StoreLocation> ClientCertificateStoreLocations { get; } =
        Enum.GetValues<StoreLocation>();

    /// <summary>Gets selectable X509 certificate find types.</summary>
    public IReadOnlyList<X509FindType> ClientCertificateFindTypes { get; } =
        Enum.GetValues<X509FindType>();

    /// <summary>Gets MQTTnet callback and provider options that are now mapped through composition properties.</summary>
    public IReadOnlyList<string> CallbackOnlyOptions { get; } =
    [
        nameof(ClientOptionsConfigurator),
        nameof(TlsOptionsConfigurator),
        nameof(WebSocketOptionsConfigurator),
        nameof(StreamProvider),
        nameof(ClientCertificateProvider),
        nameof(CertificateValidationHandler),
        nameof(CertificateSelectionHandler),
        nameof(EnhancedAuthenticationHandler),
    ];

    /// <summary>Gets or sets an optional client-options composition callback.</summary>
    internal Action<MqttClientOptionsBuilder>? ClientOptionsConfigurator { get; set; }

    /// <summary>Gets or sets an optional MQTT client stream provider composition hook.</summary>
    internal IMqttClientStreamProvider? StreamProvider { get; set; }

    /// <summary>Gets or sets an optional TLS-options composition callback.</summary>
    internal Action<MqttClientTlsOptionsBuilder>? TlsOptionsConfigurator { get; set; }

    /// <summary>Gets or sets an optional WebSocket-options composition callback.</summary>
    internal Action<MqttClientWebSocketOptionsBuilder>? WebSocketOptionsConfigurator { get; set; }

    /// <summary>Gets or sets an optional client-certificate provider callback.</summary>
    internal Func<X509CertificateCollection>? ClientCertificateProvider { get; set; }

    /// <summary>Gets or sets an optional certificate validation callback.</summary>
    internal Func<MqttClientCertificateValidationEventArgs, bool>? CertificateValidationHandler { get; set; }

    /// <summary>Gets or sets an optional certificate selection callback.</summary>
    internal Func<MqttClientCertificateSelectionEventArgs, X509Certificate>? CertificateSelectionHandler { get; set; }

    /// <summary>Gets or sets an optional enhanced-authentication handler.</summary>
    internal IMqttEnhancedAuthenticationHandler? EnhancedAuthenticationHandler { get; set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _certificates.Dispose();

    /// <summary>Builds the client options. Their certificates stay valid until this view model is disposed.</summary>
    /// <returns>The MQTTnet client options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal MqttClientOptions BuildClientOptions() => Build(_certificates);

    /// <summary>Builds a connection request that owns its certificates.</summary>
    /// <returns>The request for <see cref="IToolkitSession.ConnectAsync"/>, which releases the certificates with the connection.</returns>
    internal ConnectRequest BuildConnectRequest()
    {
        var certificates = new CertificateSet();
        try
        {
            var policy = ReconnectAutomatically
                ? MqttReconnectPolicy.Exponential(FirstReconnectDelay, LongestReconnectDelay, 0)
                : null;
            return new(Build(certificates), policy) { Resources = certificates };
        }
        catch
        {
            certificates.Dispose();
            throw;
        }
    }

    /// <summary>Builds the client options.</summary>
    /// <param name="certificates">Receives the loaded certificates.</param>
    /// <returns>The MQTTnet client options.</returns>
    private MqttClientOptions Build(CertificateSet certificates)
    {
        var builder = new MqttClientOptionsBuilder()
            .WithClientId(ClientId)
            .WithProtocolVersion(ProtocolVersion)
            .WithCleanStart(CleanStart)
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(Math.Max(0, KeepAliveSeconds)))
            .WithTimeout(TimeSpan.FromSeconds(Math.Max(1, TimeoutSeconds)))
            .WithTryPrivate(TryPrivate);

        if (DisablePacketFragmentation)
        {
            _ = builder.WithoutPacketFragmentation();
        }

        ConfigureTransport(builder);
        if (StreamProvider is not null)
        {
            _ = builder.WithStreamProvider(StreamProvider);
        }

        ConfigureCredentials(builder);
        ConfigureTls(builder, certificates);
        ConfigureWill(builder);
        if (SupportsMqtt5)
        {
            ConfigureMqtt5(builder);
            ConfigureEnhancedAuthentication(builder);
        }

        ClientOptionsConfigurator?.Invoke(builder);
        var options = builder.Build();
        ConfigureBuiltTcpOptions(options);
        options.ValidateFeatures = ValidateFeatures;
        options.WriterBufferSize = WriterBufferSize;
        options.WriterBufferSizeMax = WriterBufferSizeMax;
        return options;
    }
}
