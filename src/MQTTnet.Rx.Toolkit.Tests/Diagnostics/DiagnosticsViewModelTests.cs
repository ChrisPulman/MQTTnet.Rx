// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests.Diagnostics;

/// <summary>Verifies the connection test of the workspace.</summary>
public sealed class DiagnosticsViewModelTests
{
    /// <summary>The broker address.</summary>
    private const string Host = "127.0.0.1";

    /// <summary>The number of steps.</summary>
    private const int StepCount = 7;

    /// <summary>The password that must stay out of the report.</summary>
    private const string Password = "p4ss";

    /// <summary>Checks that the test uses the settings with another client identifier and that the report has no secrets.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SettingsAreTestedWithTemporaryClientAsync()
    {
        using var clients = new Recording<string>();
        await using var broker = await LoopbackBroker.StartAsync(server => server.ValidatingConnectionAsync += args =>
        {
            clients.Add($"{args.ClientId} {args.UserName} {args.Password}");
            return Task.CompletedTask;
        });
        await using var host = new ToolkitModelHost();
        var connection = host.Model.Connection;
        var diagnostics = host.Model.Diagnostics;
        connection.Host = Host;
        connection.Port = broker.Port;
        connection.ClientId = "configured";
        connection.Username = "operator";
        connection.Password = Password;
        await diagnostics.RunCommand.Execute().FirstAsync();
        await Assert.That(diagnostics.Job.Status).IsEqualTo("The connection works.");
        await Assert.That(diagnostics.Steps).Count().IsEqualTo(StepCount);
        await Assert.That(clients.Last).StartsWith("rx-toolkit-");
        await Assert.That(clients.Last).EndsWith($" operator {Password}");
        diagnostics.UseConfiguredClientId = true;
        diagnostics.TestTopic = " ";
        await diagnostics.RunCommand.Execute().FirstAsync();
        await Assert.That(diagnostics.Steps).Count().IsEqualTo(StepCount);
        await Assert.That(clients.Last).StartsWith("configured ");
        var copied = string.Empty;
        await diagnostics.CopyCommand.Execute().FirstAsync();
        diagnostics.CopyText = text =>
        {
            copied = text;
            return Task.CompletedTask;
        };
        await diagnostics.CopyCommand.Execute().FirstAsync();
        await Assert.That(copied).StartsWith($"The connection works.{Environment.NewLine}DNS: Skipped.");
        await Assert.That(copied).DoesNotContain(Password);
        await Assert.That(host.Session.Calls.Items).IsEmpty();
    }

    /// <summary>Checks that the result names the failed step and explains the embedded broker.</summary>
    /// <param name="startsBroker">Whether the settings start the embedded broker.</param>
    /// <param name="expected">The result.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(false, "The connection fails at TCP.")]
    [Arguments(true, "The connection fails at TCP. The embedded broker runs only after Connect.")]
    public async Task FailedStepIsNamedAsync(bool startsBroker, string expected)
    {
        await using var host = new ToolkitModelHost();
        host.Model.Connection.StartEmbeddedServer = startsBroker;
        host.Model.Connection.Host = Host;
        host.Model.Connection.Port = LoopbackBroker.FindPort();
        await host.Model.Diagnostics.RunCommand.Execute().FirstAsync();
        await Assert.That(host.Model.Diagnostics.Job.Status).IsEqualTo(expected);
    }

    /// <summary>Checks which certificate settings lead to a warning.</summary>
    /// <param name="mode">The validation mode.</param>
    /// <param name="ignoresChain">Whether chain errors are ignored.</param>
    /// <param name="allowsUntrusted">Whether untrusted certificates are allowed.</param>
    /// <param name="expected">Whether the settings check the certificate.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments((int)CertificateValidationMode.PinnedThumbprint, true, true, true)]
    [Arguments((int)CertificateValidationMode.AllowAll, false, false, false)]
    [Arguments((int)CertificateValidationMode.System, false, false, true)]
    [Arguments((int)CertificateValidationMode.System, true, false, false)]
    [Arguments((int)CertificateValidationMode.System, false, true, false)]
    public async Task LaxSettingsAreRecognizedAsync(int mode, bool ignoresChain, bool allowsUntrusted, bool expected)
    {
        using var connection = new ConnectionOptionsViewModel
        {
            CertificateValidationMode = (CertificateValidationMode)mode,
            IgnoreCertificateChainErrors = ignoresChain,
            AllowUntrustedCertificates = allowsUntrusted,
        };
        await Assert.That(DiagnosticsViewModel.ChecksTrust(connection)).IsEqualTo(expected);
    }

    /// <summary>Checks that a warning appears in the result.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task WarningIsSummarizedAsync()
    {
        using var certificate = TestCertificates.CreateServer(null);
        using var broker = await TlsLoopbackBroker.StartAsync(certificate);
        await using var host = new ToolkitModelHost();
        var connection = host.Model.Connection;
        connection.Host = "localhost";
        connection.Port = broker.Port;
        connection.UseTls = true;
        connection.IgnoreCertificateChainErrors = true;
        await host.Model.Diagnostics.RunCommand.Execute().FirstAsync();
        await Assert.That(host.Model.Diagnostics.Job.Status).IsEqualTo("The connection works, but needs attention.");
    }

    /// <summary>Checks that unusable settings and topics are reported without a test.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnusableInputIsReportedAsync()
    {
        await using var host = new ToolkitModelHost();
        var diagnostics = host.Model.Diagnostics;
        diagnostics.TestTopic = "test/#";
        await diagnostics.RunCommand.Execute().FirstAsync();
        await Assert.That(diagnostics.Job.Status).StartsWith("Connection test failed: ");
        await Assert.That(host.FindLog("Connection test")).Count().IsEqualTo(1);
        diagnostics.TestTopic = string.Empty;
        host.Model.Connection.UseTls = true;
        host.Model.Connection.CertificateValidationMode = CertificateValidationMode.PinnedThumbprint;
        await diagnostics.RunCommand.Execute().FirstAsync();
        await Assert.That(diagnostics.Job.Status).Contains("thumbprint");
        await Assert.That(diagnostics.Steps).IsEmpty();
        await Assert.That(diagnostics.Job.IsRunning).IsFalse();
    }
}
