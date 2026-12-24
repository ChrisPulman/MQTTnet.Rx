// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Security;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies how the settings of the embedded broker are checked, translated and described.</summary>
public sealed class BrokerSettingsTests
{
    /// <summary>The port of the unencrypted endpoint.</summary>
    private const int Port = 1883;

    /// <summary>The port of the encrypted endpoint.</summary>
    private const int TlsPort = 8883;

    /// <summary>The required user name.</summary>
    private const string UserName = "operator";

    /// <summary>The name of the certificate file.</summary>
    private const string CertificateFile = "server.pfx";

    /// <summary>The required password.</summary>
    private const string Password = "s\u00e9cret";

    /// <summary>Checks that both credentials must match.</summary>
    /// <param name="userName">The user name of a client.</param>
    /// <param name="password">The password of a client.</param>
    /// <param name="expected">Whether the client can connect.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(UserName, Password, true)]
    [Arguments(UserName, "secret", false)]
    [Arguments("Operator", Password, false)]
    [Arguments(null, null, false)]
    public async Task CredentialsMustMatchAsync(string? userName, string? password, bool expected)
    {
        var credentials = new BrokerCredentials(UserName, Password);
        var bytes = password is null ? null : Encoding.UTF8.GetBytes(password);
        await Assert.That(credentials.Accepts(userName, bytes)).IsEqualTo(expected);
    }

    /// <summary>Checks that texts for a log contain no password.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TextsHidePasswordsAsync()
    {
        var settings = new BrokerSettings { Credentials = new(UserName, Password), Tls = new(TlsPort, CertificateFile, Password, true) };
        var text = settings.ToString();
        await Assert.That(text).DoesNotContain(Password);
        await Assert.That(text).Contains(UserName);
        await Assert.That(text).Contains(CertificateFile);
    }

    /// <summary>Checks that the initial settings are the defaults of MQTTnet on the loopback addresses.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task InitialSettingsAreDefaultsAsync()
    {
        using var certificates = new CertificateSet();
        var expected = new MqttServerOptionsBuilder().Build();
        var options = new EmbeddedBrokerOptions(Port, BrokerBindScope.Loopback, null);
        var built = options.Build(new(), certificates, true);
        await Assert.That(built.DefaultEndpointOptions.IsEnabled).IsTrue();
        await Assert.That(built.DefaultEndpointOptions.Port).IsEqualTo(Port);
        await Assert.That(built.DefaultEndpointOptions.BoundInterNetworkAddress).IsEqualTo(IPAddress.Loopback);
        await Assert.That(built.DefaultEndpointOptions.BoundInterNetworkV6Address).IsEqualTo(IPAddress.IPv6Loopback);
        await Assert.That(built.TlsEndpointOptions.IsEnabled).IsFalse();
        await Assert.That(built.EnablePersistentSessions).IsFalse();
        await Assert.That(built.MaxPendingMessagesPerClient).IsEqualTo(BrokerSettings.DefaultMaxPendingMessages);
        await Assert.That(built.PendingMessagesOverflowStrategy).IsEqualTo(expected.PendingMessagesOverflowStrategy);
    }

    /// <summary>Checks that all changed settings reach MQTTnet.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ChangedSettingsReachServerAsync()
    {
        const int pendingMessages = 5;
        using var directory = new TemporaryDirectory();
        using var certificates = new CertificateSet();
        using var certificate = TestCertificates.CreateServer(null);
        var path = directory.CreateFilePath(CertificateFile);
        await File.WriteAllBytesAsync(path, certificate.Export(X509ContentType.Pkcs12, Password));
        var options = new EmbeddedBrokerOptions(Port, BrokerBindScope.AllInterfaces, null)
        {
            Settings = new()
            {
                MaxPendingMessages = pendingMessages,
                OverflowStrategy = MqttPendingMessagesOverflowStrategy.DropNewMessage,
                PersistentSessions = true,
                Tls = new(TlsPort, path, Password, true),
            },
        };
        var built = options.Build(new(), certificates, false);
        await Assert.That(built.DefaultEndpointOptions.IsEnabled).IsFalse();
        await Assert.That(built.TlsEndpointOptions.IsEnabled).IsTrue();
        await Assert.That(built.TlsEndpointOptions.Port).IsEqualTo(TlsPort);
        await Assert.That(built.TlsEndpointOptions.BoundInterNetworkAddress).IsEqualTo(IPAddress.Any);
        await Assert.That(built.TlsEndpointOptions.BoundInterNetworkV6Address).IsEqualTo(IPAddress.None);
        await Assert.That(built.TlsEndpointOptions.CertificateProvider.GetCertificate().Thumbprint).IsEqualTo(certificate.Thumbprint);
        await Assert.That(built.EnablePersistentSessions).IsTrue();
        await Assert.That(built.MaxPendingMessagesPerClient).IsEqualTo(pendingMessages);
        await Assert.That(built.PendingMessagesOverflowStrategy).IsEqualTo(MqttPendingMessagesOverflowStrategy.DropNewMessage);
    }

    /// <summary>Checks that an unusable certificate file is explained.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnusableCertificateIsExplainedAsync()
    {
        using var directory = new TemporaryDirectory();
        using var certificates = new CertificateSet();
        using var certificate = TestCertificates.CreateServer(null);
        using var publicPart = X509CertificateLoader.LoadCertificate(certificate.Export(X509ContentType.Cert));
        var path = directory.CreateFilePath(CertificateFile);
        await Assert.That(() => Build(string.Empty)).Throws<InvalidOperationException>().WithMessageContaining("needs a certificate file");
        await Assert.That(() => Build(path)).Throws<InvalidOperationException>().WithMessageContaining(path);
        await File.WriteAllBytesAsync(path, publicPart.Export(X509ContentType.Pkcs12));
        await Assert.That(() => Build(path)).Throws<InvalidOperationException>().WithMessageContaining("no private key");

        MqttServerOptions Build(string file) =>
            CreateOptions(BrokerBindScope.Loopback, null, new(TlsPort, file, string.Empty, false)).Build(new(), certificates, false);
    }

    /// <summary>Checks the description of the endpoints and the ports that belong to the broker.</summary>
    /// <param name="hasTls">Whether the broker has an encrypted endpoint.</param>
    /// <param name="isRequired">Whether the broker accepts only encrypted connections.</param>
    /// <param name="scope">The bind scope.</param>
    /// <param name="expected">The expected text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(false, false, (int)BrokerBindScope.Loopback, "port 1883 (this computer only)")]
    [Arguments(true, false, (int)BrokerBindScope.AllInterfaces, "port 1883 and TLS port 8883 (all network interfaces)")]
    [Arguments(true, true, (int)BrokerBindScope.Loopback, "TLS port 8883 (this computer only)")]
    public async Task EndpointsAreDescribedAsync(bool hasTls, bool isRequired, int scope, string expected)
    {
        var options = CreateOptions((BrokerBindScope)scope, null, hasTls ? new(TlsPort, CertificateFile, string.Empty, isRequired) : null);
        await Assert.That(options.Describe()).IsEqualTo(expected);
        await Assert.That(options.Uses(Port)).IsEqualTo(!isRequired);
        await Assert.That(options.Uses(TlsPort)).IsEqualTo(hasTls);
    }

    /// <summary>Checks the warning about a broker that other computers can reach.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task WarningExplainsExposureAsync()
    {
        var credentials = new BrokerCredentials(UserName, Password);
        var tls = new BrokerTls(TlsPort, CertificateFile, string.Empty, true);
        await Assert.That(CreateOptions(BrokerBindScope.Loopback, null, null).GetExposureWarning()).IsNull();
        await Assert.That(CreateOptions(BrokerBindScope.AllInterfaces, null, tls).GetExposureWarning()).Contains("without a password");
        await Assert.That(CreateOptions(BrokerBindScope.AllInterfaces, credentials, null).GetExposureWarning()).Contains("sent unencrypted");
        await Assert.That(CreateOptions(BrokerBindScope.AllInterfaces, credentials, tls).GetExposureWarning()!).DoesNotContain("password");
    }

    /// <summary>Checks that only warnings and errors of the broker reach the log.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LoggerKeepsWarningsAndErrorsAsync()
    {
        using var outputs = new SessionOutputs(TimeProvider.System);
        using var log = new Recording<MqttLogEntry>(outputs.Log);
        const string source = "Server";
        var logger = new BrokerLogger(outputs);
        await Assert.That(logger.IsEnabled).IsTrue();
        logger.Publish(MqttNetLogLevel.Info, source, "ignored {0}", ["a"], null);
        logger.Publish(MqttNetLogLevel.Warning, source, "client {0} left", ["a"], null);
        logger.Publish(MqttNetLogLevel.Warning, source, "100 {percent}", null, null);
        logger.Publish(MqttNetLogLevel.Error, source, "failed", [], new IOException("outer", new TimeoutException("inner")));
        await Assert.That(Array.ConvertAll(log.Items, static entry => (entry.Level, entry.Message))).IsEquivalentTo(new[]
        {
            (ToolkitLogLevel.Warning, "client a left"),
            (ToolkitLogLevel.Warning, "100 {percent}"),
            (ToolkitLogLevel.Error, "failed: inner"),
        });
        await Assert.That(log.Last.Source).IsEqualTo(EmbeddedBrokerHost.LogSource);
    }

    /// <summary>Creates broker options.</summary>
    /// <param name="scope">The bind scope.</param>
    /// <param name="credentials">The required credentials, or null.</param>
    /// <param name="tls">The encrypted endpoint, or null.</param>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static EmbeddedBrokerOptions CreateOptions(BrokerBindScope scope, BrokerCredentials? credentials, BrokerTls? tls) =>
        new(Port, scope, null) { Settings = new() { Credentials = credentials, Tls = tls } };
}
