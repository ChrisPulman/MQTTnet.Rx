// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Shows the latest value of a topic and publishes new values.</summary>
internal sealed partial class DashboardTileView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="DashboardTileView"/> class.</summary>
    public DashboardTileView() => InitializeComponent();

    /// <summary>Gets or sets the tile.</summary>
    internal DashboardTileViewModel? ViewModel
    {
        get => DataContext as DashboardTileViewModel;
        set => DataContext = value;
    }
}
