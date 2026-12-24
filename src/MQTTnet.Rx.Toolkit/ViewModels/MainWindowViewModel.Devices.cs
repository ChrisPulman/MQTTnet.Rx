// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Contains the devices and the retained messages of the Toolkit window.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Gets the devices.</summary>
    public DevicesViewModel Devices => field ??= _context.Own(new DevicesViewModel(_context));

    /// <summary>Gets the scan of retained messages.</summary>
    public RetainedMessagesViewModel RetainedMessages => field ??= _context.Own(new RetainedMessagesViewModel(_context, () => Connection, Devices.Observe));

    /// <summary>Looks for devices in every received message.</summary>
    private void ObserveDevices()
    {
        var devices = Devices;
        _ = _context.Own(_context.Session.Messages.SubscribePrimitives(observed =>
        {
            var message = observed.Message;
            devices.Observe(new(message.Topic, message.RawPayload, message.Retain, message.Timestamp));
        }));
    }
}
