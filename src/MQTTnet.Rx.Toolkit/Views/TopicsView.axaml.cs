// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Views;

/// <summary>Shows the observed topics and the messages of the selected branch.</summary>
internal sealed partial class TopicsView : UserControl
{
    /// <summary>The time between two updates.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    /// <summary>Initializes a new instance of the <see cref="TopicsView"/> class.</summary>
    public TopicsView()
    {
        InitializeComponent();
        MessagesDataGrid.ShareSelectionWhileVisible();
        this.RefreshWhileVisible<MainWindowViewModel>(Interval, static model => model.History.Refresh());
    }
}
