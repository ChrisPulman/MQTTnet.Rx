// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;

namespace MQTTnet.Rx.Toolkit.Views;

/// <summary>Subscribes to topic filters and lists the subscriptions.</summary>
internal sealed partial class SubscriptionSection : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="SubscriptionSection"/> class.</summary>
    public SubscriptionSection() => InitializeComponent();
}
