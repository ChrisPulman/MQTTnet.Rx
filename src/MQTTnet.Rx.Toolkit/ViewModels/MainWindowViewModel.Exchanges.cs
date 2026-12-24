// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Pairs MQTT requests with their answers.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets the analysis of requests and answers.</summary>
    public ExchangesViewModel Exchanges { get; } = context.Own(new ExchangesViewModel(context));
}
