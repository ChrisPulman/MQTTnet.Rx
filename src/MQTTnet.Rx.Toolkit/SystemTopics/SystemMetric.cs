// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.SystemTopics;

/// <summary>Describes the latest value of a system topic.</summary>
/// <param name="Topic">The topic.</param>
/// <param name="Group">The group.</param>
/// <param name="Name">The name in the words of the user.</param>
/// <param name="Value">The value with its unit.</param>
/// <param name="Change">The difference from the previous value, or an empty string.</param>
/// <param name="UpdatedAt">The local time of the value.</param>
internal sealed record SystemMetric(string Topic, SystemMetricGroup Group, string Name, string Value, string Change, DateTimeOffset UpdatedAt);
