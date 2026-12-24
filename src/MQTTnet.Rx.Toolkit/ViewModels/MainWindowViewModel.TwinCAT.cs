// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Configures the TwinCAT structure publisher owned by the connected session.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets editable TwinCAT bridge settings.</summary>
    public TwinCatBridgeViewModel TwinCat { get; } = new();

#if !WINDOWS
    /// <summary>Reports that this build has no TwinCAT configuration.</summary>
    /// <param name="cancellationToken">The command cancellation token.</param>
    /// <returns>This method does not return.</returns>
    /// <exception cref="PlatformNotSupportedException">Always thrown, because the portable build has no ADS driver.</exception>
    private static Task UnsupportedTwinCatConfiguration(CancellationToken cancellationToken) =>
        throw new PlatformNotSupportedException("TwinCAT configuration requires the Windows Toolkit build.");
#endif

    /// <summary>Exports settings for reuse by an application using the TwinCAT library.</summary>
    /// <returns>The asynchronous configuration operation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ExportTwinCatConfigurationAsync() =>
#if WINDOWS
        Operations.RunAsync("Export TwinCAT configuration", _ =>
        {
            TwinCat.ConfigurationJson = TwinCat.ExportConfiguration();
            return Task.CompletedTask;
        });
#else
        Operations.RunAsync("Export TwinCAT configuration", UnsupportedTwinCatConfiguration);
#endif

    /// <summary>Applies a saved TwinCAT bridge configuration to the editors.</summary>
    /// <returns>The asynchronous configuration operation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ImportTwinCatConfigurationAsync() =>
#if WINDOWS
        Operations.RunAsync("Import TwinCAT configuration", _ =>
        {
            TwinCat.ImportConfiguration();
            return Task.CompletedTask;
        });
#else
        Operations.RunAsync("Import TwinCAT configuration", UnsupportedTwinCatConfiguration);
#endif

    /// <summary>Starts publishing every member of the configured PLC structure.</summary>
    /// <returns>The asynchronous bridge startup operation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task StartTwinCatBridgeAsync() => Operations.RunAsync(
        "Subscribe structure",
        cancellationToken => _context.Session.StartTwinCatBridgeAsync(TwinCat, cancellationToken));

    /// <summary>Stops the active PLC structure publisher.</summary>
    /// <returns>The asynchronous bridge stop operation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task StopTwinCatBridgeAsync() => Operations.RunAsync("Stop structure", _context.Session.StopTwinCatBridgeAsync);
}
