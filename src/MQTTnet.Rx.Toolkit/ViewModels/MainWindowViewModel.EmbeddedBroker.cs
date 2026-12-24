// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Configures and monitors the embedded broker, and shows the metrics of the connected broker.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets the settings and the monitor of the embedded broker.</summary>
    public EmbeddedBrokerViewModel EmbeddedBroker { get; } = context.Own(new EmbeddedBrokerViewModel(context));

    /// <summary>Gets the metrics of the connected broker.</summary>
    public SystemTopicsViewModel SystemTopics { get; } = context.Own(new SystemTopicsViewModel(context));
}
