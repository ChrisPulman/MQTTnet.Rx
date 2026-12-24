// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Views;

/// <summary>Shows the problems found in observed messages.</summary>
internal sealed partial class IssuesView : UserControl
{
    /// <summary>The time between two updates.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    /// <summary>Initializes a new instance of the <see cref="IssuesView"/> class.</summary>
    public IssuesView()
    {
        InitializeComponent();
        this.RefreshWhileVisible<MainWindowViewModel>(Interval, model =>
        {
            model.Issues.Refresh();
            IssuesDataGrid.RestoreOrder();
        });
    }
}
