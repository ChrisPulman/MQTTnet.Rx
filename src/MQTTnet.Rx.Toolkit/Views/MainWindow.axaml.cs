// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Views;

/// <summary>The workspace. Each area is a control of its own, so a new tab needs one line in the markup.</summary>
internal sealed partial class MainWindow : Window
{
    /// <summary>Initializes a new instance of the <see cref="MainWindow"/> class.</summary>
    public MainWindow() => InitializeComponent();

    /// <summary>Gets or sets the view model shared by every area.</summary>
    internal MainWindowViewModel? ViewModel
    {
        get => DataContext as MainWindowViewModel;
        set => DataContext = value;
    }
}
