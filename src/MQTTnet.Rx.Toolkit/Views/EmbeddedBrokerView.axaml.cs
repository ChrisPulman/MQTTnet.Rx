// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Threading;

namespace MQTTnet.Rx.Toolkit.Views;

/// <summary>Configures and monitors the embedded broker.</summary>
internal sealed partial class EmbeddedBrokerView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="EmbeddedBrokerView"/> class.</summary>
    public EmbeddedBrokerView()
    {
        InitializeComponent();

        // The command of the button runs after this event and needs the data context of the open flyout.
        ConfirmClearRetainedButton.Click += (_, _) => Dispatcher.UIThread.Post(ClearRetainedButton.Flyout!.Hide);
    }
}
