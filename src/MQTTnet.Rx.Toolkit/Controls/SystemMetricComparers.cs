// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using MQTTnet.Rx.Toolkit.SystemTopics;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Provides the sort order of the columns of the broker metrics table.</summary>
internal static class SystemMetricComparers
{
    /// <summary>Gets the order by change.</summary>
    public static IComparer Change { get; } = LiveRowComparer<SystemMetric>.ByText(static metric => metric.Change);

    /// <summary>Gets the order by group.</summary>
    public static IComparer Group { get; } = LiveRowComparer<SystemMetric>.ByValue(static metric => (int)metric.Group);

    /// <summary>Gets the order by name.</summary>
    public static IComparer Name { get; } = LiveRowComparer<SystemMetric>.ByText(static metric => metric.Name);

    /// <summary>Gets the order by topic.</summary>
    public static IComparer Topic { get; } = LiveRowComparer<SystemMetric>.ByText(static metric => metric.Topic);

    /// <summary>Gets the order by the time of the value.</summary>
    public static IComparer UpdatedAt { get; } = LiveRowComparer<SystemMetric>.ByValue(static metric => metric.UpdatedAt);

    /// <summary>Gets the order by value.</summary>
    public static IComparer Value { get; } = LiveRowComparer<SystemMetric>.ByText(static metric => metric.Value);
}
