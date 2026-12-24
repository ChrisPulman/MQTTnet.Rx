// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Avalonia;
using ReactiveUI.Avalonia;

namespace MQTTnet.Rx.Toolkit;

/// <summary>Starts the MQTT Toolkit desktop application.</summary>
internal static class Program
{
    /// <summary>Gets or sets the step that selects the window system. Tests select one without a display.</summary>
    internal static Func<AppBuilder, AppBuilder> SelectPlatform { get; set; } = AppBuilderDesktopExtensions.UsePlatformDetect;

    /// <summary>Runs the application until its window closes.</summary>
    /// <param name="args">The desktop command-line arguments.</param>
    /// <returns>The exit code.</returns>
    [STAThread]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Main(string[] args) =>
        SelectPlatform(AppBuilder.Configure<App>())
            .UseReactiveUI(static _ => { })
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
}
