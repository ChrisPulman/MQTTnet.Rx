// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.Views;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the start and the end of the application.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class ProgramTests
{
    /// <summary>Checks that the program shows the workspace and ends when it is closed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ProgramRunsUntilWindowClosesAsync()
    {
        var selectPlatform = Program.SelectPlatform;
        var titles = new List<string?>();
        Program.SelectPlatform = builder => selectPlatform(builder)
            .UseHeadless(new())
            .AfterSetup(_ => Dispatcher.UIThread.Post(CloseMainWindow, titles, DispatcherPriority.Background));
        try
        {
            await Assert.That(Program.Main([])).IsEqualTo(0);
        }
        finally
        {
            Program.SelectPlatform = selectPlatform;

            // The lifetime would shut down the dispatcher of each later test that closes its window.
            (Application.Current?.ApplicationLifetime as IDisposable)?.Dispose();
        }

        await Assert.That(titles).Count().IsEqualTo(1);
        await Assert.That(titles[0]).IsEqualTo("MQTTnet.Rx Toolkit");
    }

    /// <summary>Checks that the window closes when the session cannot be released.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailedCleanupStillClosesWindowAsync()
    {
        var session = new FakeToolkitSession { DisposeError = new IOException("Broken pipe") };
        var window = ((App)Application.Current!).CreateMainWindow(session);
        window.Show();
        window.Close();
        Dispatcher.UIThread.RunJobs();
        await Assert.That(window.IsVisible).IsFalse();
        await Assert.That(session.DisposeCount).IsEqualTo(1);
    }

    /// <summary>Closes the window of the running program.</summary>
    /// <param name="titles">Receives the title of the window.</param>
    private static void CloseMainWindow(object? titles)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: MainWindow window })
        {
            return;
        }

        ((List<string?>)titles!).Add(window.Title);
        window.Close();
    }
}
