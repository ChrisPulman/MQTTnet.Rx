// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Contains the connection test of the Toolkit window.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets the connection test.</summary>
    public DiagnosticsViewModel Diagnostics => field ??= _context.Own(new DiagnosticsViewModel(_context, () => Connection));
}
