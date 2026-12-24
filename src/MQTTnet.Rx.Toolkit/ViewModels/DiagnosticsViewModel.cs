// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Tests the configured connection step by step with a temporary client.</summary>
/// <param name="context">The shared Toolkit services.</param>
/// <param name="getConnection">Finds the current connection editor.</param>
internal sealed partial class DiagnosticsViewModel(ToolkitContext context, Func<ConnectionOptionsViewModel> getConnection) : ViewModelBase, IDisposable
{
    /// <summary>Stores the topic of the test message.</summary>
    [Reactive]
    private string _testTopic = "mqttnet-rx-toolkit/diagnostics";

    /// <summary>Stores whether the test connects with the configured client identifier.</summary>
    [Reactive]
    private bool _useConfiguredClientId;

    /// <summary>Gets the running test.</summary>
    public BackgroundJob Job { get; } = new(context, "Connection test", "The test uses the settings on the left and a separate connection. An open connection stays as it is.");

    /// <summary>Gets the finished steps.</summary>
    public ObservableCollection<DiagnosticStep> Steps { get; } = [];

    /// <summary>Gets or sets the function that copies a text to the clipboard.</summary>
    internal Func<string, Task> CopyText { get; set; } = static _ => Task.CompletedTask;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Job.Dispose();

    /// <summary>Determines whether the settings check the issuer or the thumbprint of the server certificate.</summary>
    /// <param name="connection">The settings.</param>
    /// <returns><see langword="false"/> when the settings accept certificates with problems.</returns>
    internal static bool ChecksTrust(ConnectionOptionsViewModel connection) => connection.CertificateValidationMode switch
    {
        CertificateValidationMode.PinnedThumbprint => true,
        CertificateValidationMode.System => !connection.AllowUntrustedCertificates && !connection.IgnoreCertificateChainErrors,
        _ => false,
    };

    /// <summary>Shows a finished step.</summary>
    /// <param name="step">The step.</param>
    private void Add(DiagnosticStep step)
    {
        Steps.Add(step);
        if (step.Stage < DiagnosticStage.Publish)
        {
            Job.Status = $"Testing {DiagnosticStep.GetName(step.Stage + 1)}.";
        }
    }

    /// <summary>Cancels the test.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Cancel() => Job.Cancel();

    /// <summary>Copies the results as text.</summary>
    /// <returns>A task that completes when the text is on the clipboard.</returns>
    [ReactiveCommand]
    private Task CopyAsync()
    {
        var text = new StringBuilder(Job.Status);
        foreach (var step in Steps)
        {
            _ = text.AppendLine().Append(step.ToReport());
        }

        return CopyText(text.ToString());
    }

    /// <summary>Runs the test.</summary>
    /// <returns>A task that completes when the test has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task RunAsync() => Job.RunAsync(async cancellationToken =>
    {
        // The editors belong to the UI thread, so everything is read before the first await.
        Steps.Clear();
        var topic = TestTopic.Trim();
        if (topic.Length != 0)
        {
            MqttTopicValidator.ThrowIfInvalid(topic);
        }

        var connection = getConnection();
        var request = connection.BuildConnectRequest();
        using var resources = request.Resources;
        if (!UseConfiguredClientId)
        {
            request.Options.ClientId = TemporaryClient.CreateClientId();
        }

        var note = connection.StartEmbeddedServer ? " The embedded broker runs only after Connect." : string.Empty;
        DiagnosticStep? failure = null;
        var warnings = 0;
        var diagnostics = new ConnectionDiagnostics(request.Options, topic, context.TimeProvider, Report) { ChecksTrust = ChecksTrust(connection) };
        await Task.Run(() => diagnostics.RunAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            return $"The connection fails at {failure.Name}.{note}";
        }

        return warnings == 0 ? "The connection works." : "The connection works, but needs attention.";

        void Report(DiagnosticStep step)
        {
            failure = step.IsFailed ? step : failure;
            warnings += step.IsWarning ? 1 : 0;
            context.Ui.Post(() => Add(step));
        }
    });
}
