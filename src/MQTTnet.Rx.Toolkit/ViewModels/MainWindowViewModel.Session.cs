// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows the settings of the current connection.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets the settings of the current connection.</summary>
    public SessionViewModel Session { get; } = context.Own(new SessionViewModel(context));
}
