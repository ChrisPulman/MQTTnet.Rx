// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Profiles;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Saves and loads the connection settings.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets the saved connection settings.</summary>
    public ConnectionProfilesViewModel Profiles => field ??= new(
        Log,
        new(_layoutStore.GetSibling(ConnectionProfileStore.FileName), !OperatingSystem.IsWindows()),
        () => new(Connection, Subscription));
}
