// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Input.Platform;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Views;

/// <summary>Shows the connection test.</summary>
internal sealed partial class DiagnosticsView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="DiagnosticsView"/> class.</summary>
    public DiagnosticsView() => InitializeComponent();

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.Diagnostics.CopyText = text => TopLevel.GetTopLevel(this)!.Clipboard!.SetTextAsync(text);
        }
    }
}
