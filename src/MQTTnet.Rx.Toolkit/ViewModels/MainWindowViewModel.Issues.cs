// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows the problems found in observed messages.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets the problems found in observed messages.</summary>
    public IssueListViewModel Issues { get; } = context.Own(new IssueListViewModel(context));
}
