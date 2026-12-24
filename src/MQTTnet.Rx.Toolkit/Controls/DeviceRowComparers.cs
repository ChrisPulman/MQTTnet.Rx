// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Supplies the sort orders of the tables with devices, their values and retained messages.</summary>
internal static class DeviceRowComparers
{
    /// <summary>Gets the order of devices by the number of values.</summary>
    public static IComparer DeviceEntityCount { get; } = OfDevices(static (x, y) => x.EntityCount.CompareTo(y.EntityCount));

    /// <summary>Gets the order of devices by the time of the latest message.</summary>
    public static IComparer DeviceLastSeen { get; } = OfDevices(static (x, y) => x.LastSeen.CompareTo(y.LastSeen));

    /// <summary>Gets the order of devices by model.</summary>
    public static IComparer DeviceModel { get; } = OfDevices(static (x, y) => DiscoveryRowComparers.CompareText(x.Model, y.Model));

    /// <summary>Gets the order of devices by name.</summary>
    public static IComparer DeviceName { get; } = OfDevices(static (x, y) => DiscoveryRowComparers.CompareText(x.Name, y.Name));

    /// <summary>Gets the order of devices by note.</summary>
    public static IComparer DeviceNote { get; } = OfDevices(static (x, y) => DiscoveryRowComparers.CompareText(x.Note, y.Note));

    /// <summary>Gets the order of devices by convention.</summary>
    public static IComparer DeviceProtocol { get; } = OfDevices(static (x, y) => DiscoveryRowComparers.CompareText(x.Protocol, y.Protocol));

    /// <summary>Gets the order of devices by state.</summary>
    public static IComparer DeviceStatus { get; } = OfDevices(static (x, y) => x.Status.CompareTo(y.Status));

    /// <summary>Gets the order of values by kind.</summary>
    public static IComparer EntityKind { get; } = OfEntities(static (x, y) => DiscoveryRowComparers.CompareText(x.Kind, y.Kind));

    /// <summary>Gets the order of values by name.</summary>
    public static IComparer EntityName { get; } = OfEntities(static (x, y) => DiscoveryRowComparers.CompareText(x.Name, y.Name));

    /// <summary>Gets the order of values by topic.</summary>
    public static IComparer EntityTopic { get; } = OfEntities(static (x, y) => DiscoveryRowComparers.CompareText(x.Topic, y.Topic));

    /// <summary>Gets the order of values by unit.</summary>
    public static IComparer EntityUnit { get; } = OfEntities(static (x, y) => DiscoveryRowComparers.CompareText(x.Unit, y.Unit));

    /// <summary>Gets the order of values by content.</summary>
    public static IComparer EntityValue { get; } = OfEntities(static (x, y) => DiscoveryRowComparers.CompareText(x.Value, y.Value));

    /// <summary>Gets the order of retained messages by payload.</summary>
    public static IComparer RetainedPayload { get; } = new RowComparer<RetainedMessage>(static (x, y) => DiscoveryRowComparers.CompareText(x.Payload, y.Payload));

    /// <summary>Gets the order of retained messages by quality of service.</summary>
    public static IComparer RetainedQualityOfService { get; } = new RowComparer<RetainedMessage>(static (x, y) => x.QualityOfService.CompareTo(y.QualityOfService));

    /// <summary>Gets the order of retained messages by size.</summary>
    public static IComparer RetainedSize { get; } = new RowComparer<RetainedMessage>(static (x, y) => x.Size.CompareTo(y.Size));

    /// <summary>Gets the order of retained messages by topic.</summary>
    public static IComparer RetainedTopic { get; } = new RowComparer<RetainedMessage>(static (x, y) => DiscoveryRowComparers.CompareText(x.Topic, y.Topic));

    /// <summary>Creates an order of devices.</summary>
    /// <param name="comparison">Compares the descriptions.</param>
    /// <returns>The order.</returns>
    private static RowComparer<LiveRow<DeviceInfo>> OfDevices(Comparison<DeviceInfo> comparison) => new((x, y) => comparison(x.Item, y.Item));

    /// <summary>Creates an order of values.</summary>
    /// <param name="comparison">Compares the values.</param>
    /// <returns>The order.</returns>
    private static RowComparer<LiveRow<DeviceEntity>> OfEntities(Comparison<DeviceEntity> comparison) => new((x, y) => comparison(x.Item, y.Item));
}
