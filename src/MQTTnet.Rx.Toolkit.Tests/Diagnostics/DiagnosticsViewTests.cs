// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.Views;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests.Diagnostics;

/// <summary>Verifies the view of the connection test.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class DiagnosticsViewTests
{
    /// <summary>Checks that the view shows results and copies them.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ResultsAreShownAndCopiedAsync()
    {
        const string hint = "Renew it.";
        using var sink = RecordingLogSink.Install();
        await using var host = new ToolkitModelHost();
        var window = new Window { Content = new DiagnosticsView { DataContext = host.Model } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var copy = window.FindNamed<Button>("CopyDiagnosticsCommandButton");
        await Assert.That(copy.IsEffectivelyEnabled).IsFalse();
        await Assert.That(window.FindNamed<Button>("CancelDiagnosticsCommandButton").IsEffectivelyEnabled).IsFalse();
        var steps = host.Model.Diagnostics.Steps;
        steps.Add(new(DiagnosticStage.Dns, TimeSpan.Zero, DiagnosticResult.Passed("a")));
        steps.Add(new(DiagnosticStage.Tcp, TimeSpan.Zero, DiagnosticResult.Failed("b", string.Empty)));
        steps.Add(new(DiagnosticStage.Tls, TimeSpan.Zero, DiagnosticResult.Warning("c", hint)));
        steps.Add(new(DiagnosticStage.WebSocket, TimeSpan.Zero, DiagnosticResult.Skipped("d")));
        Dispatcher.UIThread.RunJobs();
        var hints = window.FindNamed<ItemsControl>("DiagnosticStepsItemsControl").FindAll<SelectableTextBlock>();
        await Assert.That(hints).Contains(static text => text is { IsVisible: true, Text: hint });
        await Assert.That(copy.IsEffectivelyEnabled).IsTrue();
        copy.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(await window.Clipboard!.TryGetTextAsync()).Contains($"Hint: {hint}");
        window.FindNamed<Button>("CancelDiagnosticsCommandButton").Command!.Execute(null);
        await Assert.That(sink.Problems).IsEmpty();
        ((DiagnosticsView)window.Content).DataContext = null;
        window.Close();
    }
}
