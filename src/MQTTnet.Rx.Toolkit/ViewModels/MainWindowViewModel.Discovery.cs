// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Discovery;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Contains the search for brokers of the Toolkit window.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets the search for brokers.</summary>
    public BrokerDiscoveryViewModel Discovery => field ??= _context.Own(new BrokerDiscoveryViewModel(_context, () => new(Connection, Subscription), LocalAddress.FindAll));
}
