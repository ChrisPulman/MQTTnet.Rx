// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using MQTTnet.Rx.Toolkit.Views;

namespace MQTTnet.Rx.Toolkit;

/// <summary>The desktop application and workspace lifetime owner.</summary>
internal sealed class App : Application
{
    /// <summary>Tracks whether asynchronous connection cleanup has started.</summary>
    private int _shutdownStarted;

    /// <summary>Allows the final close after connection cleanup completes.</summary>
    private bool _shutdownCompleted;

    /// <inheritdoc/>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = CreateMainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Creates a workspace with an MQTT session.</summary>
    /// <returns>The initialized workspace window.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal MainWindow CreateMainWindow() => CreateMainWindow(new MqttToolkitSessionService());

    /// <summary>Creates a workspace whose closing event owns connection cleanup.</summary>
    /// <param name="session">The session, which the window disposes when it closes.</param>
    /// <returns>The initialized workspace window.</returns>
    internal MainWindow CreateMainWindow(IToolkitSession session)
    {
        var window = new MainWindow { ViewModel = new(session) };
        window.Closing += OnMainWindowClosing;
        return window;
    }

    /// <summary>Keeps the UI responsive while pending connections are cancelled and disposed.</summary>
    /// <param name="sender">The window requesting shutdown.</param>
    /// <param name="args">The cancellable window close event.</param>
    private async void OnMainWindowClosing(object? sender, WindowClosingEventArgs args)
    {
        if (_shutdownCompleted || sender is not MainWindow { ViewModel: { } viewModel } window)
        {
            return;
        }

        args.Cancel = true;
        if (Interlocked.Exchange(ref _shutdownStarted, 1) != 0)
        {
            return;
        }

        try
        {
            await viewModel.DisposeAsync().ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            Trace.TraceError("MQTT Toolkit shutdown failed: {0}", exception);
        }
        finally
        {
            _shutdownCompleted = true;
            window.Close();
        }
    }
}
