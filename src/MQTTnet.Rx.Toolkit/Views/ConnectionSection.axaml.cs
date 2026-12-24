// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;

namespace MQTTnet.Rx.Toolkit.Views;

/// <summary>Edits the broker address, the credentials and the embedded broker.</summary>
internal sealed partial class ConnectionSection : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="ConnectionSection"/> class.</summary>
    public ConnectionSection() => InitializeComponent();
}
