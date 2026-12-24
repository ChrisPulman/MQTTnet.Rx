// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Profiles;

/// <summary>Lists every setting of a connection profile.</summary>
internal static class ProfileSettings
{
    /// <summary>Gets the settings in the order of the file.</summary>
    internal static IReadOnlyList<ProfileSetting> All { get; } = Create();

    /// <summary>Adds the settings of the broker address, the session and the credentials.</summary>
    /// <param name="group">The settings of the connection editor.</param>
    private static void AddConnection(ProfileSettingGroup<ConnectionOptionsViewModel> group)
    {
        group.Text("host", static editor => editor.Host, static (editor, value) => editor.Host = value);
        group.Number("port", static editor => editor.Port, static (editor, value) => editor.Port = value);
        group.Choice("transportMode", static editor => editor.TransportModes, static editor => editor.TransportMode, static (editor, value) => editor.TransportMode = value);
        group.Choice("protocolVersion", static editor => editor.ProtocolVersions, static editor => editor.ProtocolVersion, static (editor, value) => editor.ProtocolVersion = value);
        group.Address("connectionUri", "credentials in the connection URI", static editor => editor.ConnectionUri, static (editor, value) => editor.ConnectionUri = value);
        group.Address("webSocketUri", "credentials in the WebSocket URI", static editor => editor.WebSocketUri, static (editor, value) => editor.WebSocketUri = value);
        group.LocalText("clientId", static editor => editor.ClientId, static (editor, value) => editor.ClientId = value);
        group.Text("username", static editor => editor.Username, static (editor, value) => editor.Username = value);
        group.Secret("password", "MQTT password", static editor => editor.Password, static (editor, value) => editor.Password = value);
        group.Choice("passwordFormat", static editor => editor.PayloadFormats, static editor => editor.PasswordFormat, static (editor, value) => editor.PasswordFormat = value);
        group.Flag("useCredentials", static editor => editor.UseCredentials, static (editor, value) => editor.UseCredentials = value);
        group.Flag("cleanStart", static editor => editor.CleanStart, static (editor, value) => editor.CleanStart = value);
        group.Number("sessionExpirySeconds", static editor => editor.SessionExpirySeconds, static (editor, value) => editor.SessionExpirySeconds = value);
        group.Number("keepAliveSeconds", static editor => editor.KeepAliveSeconds, static (editor, value) => editor.KeepAliveSeconds = value);
        group.Number("timeoutSeconds", static editor => editor.TimeoutSeconds, static (editor, value) => editor.TimeoutSeconds = value);
        group.Flag("reconnectAutomatically", static editor => editor.ReconnectAutomatically, static (editor, value) => editor.ReconnectAutomatically = value);
        group.Flag("subscribeOnConnect", static editor => editor.SubscribeOnConnect, static (editor, value) => editor.SubscribeOnConnect = value);
        group.Flag("startEmbeddedServer", static editor => editor.StartEmbeddedServer, static (editor, value) => editor.StartEmbeddedServer = value);
        group.Number("embeddedServerPort", static editor => editor.EmbeddedServerPort, static (editor, value) => editor.EmbeddedServerPort = value);
        group.Properties("userProperties", "values of connection user properties", static editor => editor.UserProperties);
    }

    /// <summary>Adds the settings of MQTT 5 and of the MQTTnet client.</summary>
    /// <param name="group">The settings of the connection editor.</param>
    private static void AddClient(ProfileSettingGroup<ConnectionOptionsViewModel> group)
    {
        group.Number("receiveMaximum", static editor => editor.ReceiveMaximum, static (editor, value) => editor.ReceiveMaximum = value);
        group.Number("topicAliasMaximum", static editor => editor.TopicAliasMaximum, static (editor, value) => editor.TopicAliasMaximum = value);
        group.Number("maximumPacketSize", static editor => editor.MaximumPacketSize, static (editor, value) => editor.MaximumPacketSize = value);
        group.Flag("requestProblemInformation", static editor => editor.RequestProblemInformation, static (editor, value) => editor.RequestProblemInformation = value);
        group.Flag("requestResponseInformation", static editor => editor.RequestResponseInformation, static (editor, value) => editor.RequestResponseInformation = value);
        group.Flag("tryPrivate", static editor => editor.TryPrivate, static (editor, value) => editor.TryPrivate = value);
        group.Flag("disablePacketFragmentation", static editor => editor.DisablePacketFragmentation, static (editor, value) => editor.DisablePacketFragmentation = value);
        group.Flag("validateFeatures", static editor => editor.ValidateFeatures, static (editor, value) => editor.ValidateFeatures = value);
        group.Number("writerBufferSize", static editor => editor.WriterBufferSize, static (editor, value) => editor.WriterBufferSize = value);
        group.Number("writerBufferSizeMax", static editor => editor.WriterBufferSizeMax, static (editor, value) => editor.WriterBufferSizeMax = value);
        group.Text("enhancedAuthenticationMethod", static editor => editor.EnhancedAuthenticationMethod, static (editor, value) => editor.EnhancedAuthenticationMethod = value);
        group.Secret("enhancedAuthenticationData", "authentication data", static editor => editor.EnhancedAuthenticationData, static (editor, value) => editor.EnhancedAuthenticationData = value);
        group.Choice(
            "enhancedAuthenticationDataFormat",
            static editor => editor.PayloadFormats,
            static editor => editor.EnhancedAuthenticationDataFormat,
            static (editor, value) => editor.EnhancedAuthenticationDataFormat = value);
        group.Steps("enhancedAuthenticationSteps", "data of the authentication steps", static editor => editor.EnhancedAuthenticationSteps);
    }

    /// <summary>Adds the settings of the TCP transport.</summary>
    /// <param name="group">The settings of the connection editor.</param>
    private static void AddTcp(ProfileSettingGroup<ConnectionOptionsViewModel> group)
    {
        group.Choice("tcpAddressFamily", static editor => editor.AddressFamilies, static editor => editor.TcpAddressFamily, static (editor, value) => editor.TcpAddressFamily = value);
        group.Choice("tcpProtocolType", static editor => editor.ProtocolTypes, static editor => editor.TcpProtocolType, static (editor, value) => editor.TcpProtocolType = value);
        group.Flag("tcpNoDelay", static editor => editor.TcpNoDelay, static (editor, value) => editor.TcpNoDelay = value);
        group.Flag("tcpUseLinger", static editor => editor.TcpUseLinger, static (editor, value) => editor.TcpUseLinger = value);
        group.Flag("tcpLingerEnabled", static editor => editor.TcpLingerEnabled, static (editor, value) => editor.TcpLingerEnabled = value);
        group.Number("tcpLingerTimeSeconds", static editor => editor.TcpLingerTimeSeconds, static (editor, value) => editor.TcpLingerTimeSeconds = value);
        group.Flag("tcpDualMode", static editor => editor.TcpDualMode, static (editor, value) => editor.TcpDualMode = value);
        group.Text("tcpLocalAddress", static editor => editor.TcpLocalAddress, static (editor, value) => editor.TcpLocalAddress = value);
        group.Number("tcpLocalPort", static editor => editor.TcpLocalPort, static (editor, value) => editor.TcpLocalPort = value);
        group.Number("tcpBufferSize", static editor => editor.TcpBufferSize, static (editor, value) => editor.TcpBufferSize = value);
    }

    /// <summary>Adds the settings of the WebSocket transport.</summary>
    /// <param name="group">The settings of the connection editor.</param>
    private static void AddWebSocket(ProfileSettingGroup<ConnectionOptionsViewModel> group)
    {
        group.Number("webSocketKeepAliveSeconds", static editor => editor.WebSocketKeepAliveSeconds, static (editor, value) => editor.WebSocketKeepAliveSeconds = value);
        group.Flag("webSocketUseDefaultCredentials", static editor => editor.WebSocketUseDefaultCredentials, static (editor, value) => editor.WebSocketUseDefaultCredentials = value);
        group.Text("webSocketCredentialUsername", static editor => editor.WebSocketCredentialUsername, static (editor, value) => editor.WebSocketCredentialUsername = value);
        group.Secret("webSocketCredentialPassword", "WebSocket password", static editor => editor.WebSocketCredentialPassword, static (editor, value) => editor.WebSocketCredentialPassword = value);
        group.Text("webSocketCredentialDomain", static editor => editor.WebSocketCredentialDomain, static (editor, value) => editor.WebSocketCredentialDomain = value);
        group.Text("webSocketSubProtocols", static editor => editor.WebSocketSubProtocols, static (editor, value) => editor.WebSocketSubProtocols = value);
        group.Secret("webSocketHeaders", "WebSocket headers", static editor => editor.WebSocketHeaders, static (editor, value) => editor.WebSocketHeaders = value);
        group.Secret("webSocketCookies", "WebSocket cookies", static editor => editor.WebSocketCookies, static (editor, value) => editor.WebSocketCookies = value);
        group.Address("webSocketProxyAddress", "credentials in the proxy address", static editor => editor.WebSocketProxyAddress, static (editor, value) => editor.WebSocketProxyAddress = value);
        group.Text("webSocketProxyUsername", static editor => editor.WebSocketProxyUsername, static (editor, value) => editor.WebSocketProxyUsername = value);
        group.Secret("webSocketProxyPassword", "proxy password", static editor => editor.WebSocketProxyPassword, static (editor, value) => editor.WebSocketProxyPassword = value);
        group.Text("webSocketProxyDomain", static editor => editor.WebSocketProxyDomain, static (editor, value) => editor.WebSocketProxyDomain = value);
        group.Flag("webSocketProxyBypassOnLocal", static editor => editor.WebSocketProxyBypassOnLocal, static (editor, value) => editor.WebSocketProxyBypassOnLocal = value);
        group.Flag("webSocketProxyUseDefaultCredentials", static editor => editor.WebSocketProxyUseDefaultCredentials, static (editor, value) => editor.WebSocketProxyUseDefaultCredentials = value);
        group.Text("webSocketProxyBypassList", static editor => editor.WebSocketProxyBypassList, static (editor, value) => editor.WebSocketProxyBypassList = value);
        group.Flag("useWebSocketDeflate", static editor => editor.UseWebSocketDeflate, static (editor, value) => editor.UseWebSocketDeflate = value);
        group.Number("webSocketDeflateClientMaxWindowBits", static editor => editor.WebSocketDeflateClientMaxWindowBits, static (editor, value) => editor.WebSocketDeflateClientMaxWindowBits = value);
        group.Number("webSocketDeflateServerMaxWindowBits", static editor => editor.WebSocketDeflateServerMaxWindowBits, static (editor, value) => editor.WebSocketDeflateServerMaxWindowBits = value);
        group.Flag(
            "webSocketDeflateClientContextTakeover",
            static editor => editor.WebSocketDeflateClientContextTakeover,
            static (editor, value) => editor.WebSocketDeflateClientContextTakeover = value);
        group.Flag(
            "webSocketDeflateServerContextTakeover",
            static editor => editor.WebSocketDeflateServerContextTakeover,
            static (editor, value) => editor.WebSocketDeflateServerContextTakeover = value);
    }

    /// <summary>Adds the settings of TLS and the certificates.</summary>
    /// <param name="group">The settings of the connection editor.</param>
    private static void AddTls(ProfileSettingGroup<ConnectionOptionsViewModel> group)
    {
        group.Flag("useTls", static editor => editor.UseTls, static (editor, value) => editor.UseTls = value);
        group.Text("tlsTargetHost", static editor => editor.TlsTargetHost, static (editor, value) => editor.TlsTargetHost = value);
        group.Choice("sslProtocols", static editor => editor.SslProtocolOptions, static editor => editor.SslProtocols, static (editor, value) => editor.SslProtocols = value);
        group.Text("tlsApplicationProtocols", static editor => editor.TlsApplicationProtocols, static (editor, value) => editor.TlsApplicationProtocols = value);
        group.Choice("encryptionPolicy", static editor => editor.EncryptionPolicies, static editor => editor.EncryptionPolicy, static (editor, value) => editor.EncryptionPolicy = value);
        group.Flag("allowTlsRenegotiation", static editor => editor.AllowTlsRenegotiation, static (editor, value) => editor.AllowTlsRenegotiation = value);
        group.Flag("allowUntrustedCertificates", static editor => editor.AllowUntrustedCertificates, static (editor, value) => editor.AllowUntrustedCertificates = value);
        group.Flag("ignoreCertificateChainErrors", static editor => editor.IgnoreCertificateChainErrors, static (editor, value) => editor.IgnoreCertificateChainErrors = value);
        group.Flag("ignoreCertificateRevocationErrors", static editor => editor.IgnoreCertificateRevocationErrors, static (editor, value) => editor.IgnoreCertificateRevocationErrors = value);
        group.Choice("revocationMode", static editor => editor.RevocationModes, static editor => editor.RevocationMode, static (editor, value) => editor.RevocationMode = value);
        group.Choice(
            "certificateValidationMode",
            static editor => editor.CertificateValidationModes,
            static editor => editor.CertificateValidationMode,
            static (editor, value) => editor.CertificateValidationMode = value);
        group.Text("pinnedServerCertificateThumbprint", static editor => editor.PinnedServerCertificateThumbprint, static (editor, value) => editor.PinnedServerCertificateThumbprint = value);
        group.Text("trustChainCertificatePaths", static editor => editor.TrustChainCertificatePaths, static (editor, value) => editor.TrustChainCertificatePaths = value);
    }

    /// <summary>Adds the settings of the client certificate.</summary>
    /// <param name="group">The settings of the connection editor.</param>
    private static void AddClientCertificate(ProfileSettingGroup<ConnectionOptionsViewModel> group)
    {
        group.Choice(
            "clientCertificateSource",
            static editor => editor.ClientCertificateSources,
            static editor => editor.ClientCertificateSource,
            static (editor, value) => editor.ClientCertificateSource = value);
        group.Text("clientCertificatePath", static editor => editor.ClientCertificatePath, static (editor, value) => editor.ClientCertificatePath = value);
        group.Secret("clientCertificatePassword", "client certificate password", static editor => editor.ClientCertificatePassword, static (editor, value) => editor.ClientCertificatePassword = value);
        group.Choice(
            "clientCertificateStoreName",
            static editor => editor.ClientCertificateStoreNames,
            static editor => editor.ClientCertificateStoreName,
            static (editor, value) => editor.ClientCertificateStoreName = value);
        group.Choice(
            "clientCertificateStoreLocation",
            static editor => editor.ClientCertificateStoreLocations,
            static editor => editor.ClientCertificateStoreLocation,
            static (editor, value) => editor.ClientCertificateStoreLocation = value);
        group.Choice(
            "clientCertificateFindType",
            static editor => editor.ClientCertificateFindTypes,
            static editor => editor.ClientCertificateFindType,
            static (editor, value) => editor.ClientCertificateFindType = value);
        group.Text("clientCertificateFindValue", static editor => editor.ClientCertificateFindValue, static (editor, value) => editor.ClientCertificateFindValue = value);
        group.Flag("clientCertificateAllowInvalid", static editor => editor.ClientCertificateAllowInvalid, static (editor, value) => editor.ClientCertificateAllowInvalid = value);
        group.Choice(
            "certificateSelectionMode",
            static editor => editor.CertificateSelectionModes,
            static editor => editor.CertificateSelectionMode,
            static (editor, value) => editor.CertificateSelectionMode = value);
        group.Text("selectedClientCertificateThumbprint", static editor => editor.SelectedClientCertificateThumbprint, static (editor, value) => editor.SelectedClientCertificateThumbprint = value);
    }

    /// <summary>Adds the settings of the will message.</summary>
    /// <param name="group">The settings of the connection editor.</param>
    private static void AddWill(ProfileSettingGroup<ConnectionOptionsViewModel> group)
    {
        group.Text("willTopic", static editor => editor.WillTopic, static (editor, value) => editor.WillTopic = value);
        group.Text("willPayload", static editor => editor.WillPayload, static (editor, value) => editor.WillPayload = value);
        group.Choice("willPayloadFormat", static editor => editor.PayloadFormats, static editor => editor.WillPayloadFormat, static (editor, value) => editor.WillPayloadFormat = value);
        group.Choice(
            "willPayloadFormatIndicator",
            static editor => editor.PayloadFormatIndicators,
            static editor => editor.WillPayloadFormatIndicator,
            static (editor, value) => editor.WillPayloadFormatIndicator = value);
        group.Choice(
            "willQualityOfService",
            static editor => editor.QualityOfServiceLevels,
            static editor => editor.WillQualityOfService,
            static (editor, value) => editor.WillQualityOfService = value);
        group.Flag("willRetain", static editor => editor.WillRetain, static (editor, value) => editor.WillRetain = value);
        group.Number("willDelaySeconds", static editor => editor.WillDelaySeconds, static (editor, value) => editor.WillDelaySeconds = value);
        group.Number("willMessageExpirySeconds", static editor => editor.WillMessageExpirySeconds, static (editor, value) => editor.WillMessageExpirySeconds = value);
        group.Text("willContentType", static editor => editor.WillContentType, static (editor, value) => editor.WillContentType = value);
        group.Text("willResponseTopic", static editor => editor.WillResponseTopic, static (editor, value) => editor.WillResponseTopic = value);
        group.Text("willCorrelationData", static editor => editor.WillCorrelationData, static (editor, value) => editor.WillCorrelationData = value);
        group.Choice(
            "willCorrelationDataFormat",
            static editor => editor.PayloadFormats,
            static editor => editor.WillCorrelationDataFormat,
            static (editor, value) => editor.WillCorrelationDataFormat = value);
        group.Properties("willUserProperties", "values of will user properties", static editor => editor.WillUserProperties);
    }

    /// <summary>Adds the settings of the subscription requested after connecting.</summary>
    /// <param name="group">The settings of the subscription editor.</param>
    private static void AddSubscription(ProfileSettingGroup<SubscriptionViewModel> group)
    {
        group.Text("subscriptionTopicFilter", static editor => editor.TopicFilter, static (editor, value) => editor.TopicFilter = value);
        group.Choice(
            "subscriptionQualityOfService",
            static editor => editor.QualityOfServiceLevels,
            static editor => editor.QualityOfService,
            static (editor, value) => editor.QualityOfService = value);
        group.Flag("subscriptionNoLocal", static editor => editor.NoLocal, static (editor, value) => editor.NoLocal = value);
        group.Flag("subscriptionRetainAsPublished", static editor => editor.RetainAsPublished, static (editor, value) => editor.RetainAsPublished = value);
        group.Choice(
            "subscriptionRetainHandling",
            static editor => editor.RetainHandlingOptions,
            static editor => editor.RetainHandling,
            static (editor, value) => editor.RetainHandling = value);
        group.Number("subscriptionIdentifier", static editor => editor.SubscriptionIdentifier, static (editor, value) => editor.SubscriptionIdentifier = value);
        group.Properties("subscriptionUserProperties", "values of subscription user properties", static editor => editor.UserProperties);
    }

    /// <summary>Creates the list of settings.</summary>
    /// <returns>The settings.</returns>
    private static List<ProfileSetting> Create()
    {
        List<ProfileSetting> settings = [];
        var connection = new ProfileSettingGroup<ConnectionOptionsViewModel>(static editors => editors.Connection, settings);
        AddConnection(connection);
        AddClient(connection);
        AddTcp(connection);
        AddWebSocket(connection);
        AddTls(connection);
        AddClientCertificate(connection);
        AddWill(connection);
        AddSubscription(new(static editors => editors.Subscription, settings));
        return settings;
    }
}
