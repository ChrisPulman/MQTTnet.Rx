// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.SystemTopics;

/// <summary>Describes the meaning of a system topic.</summary>
/// <param name="Group">The group.</param>
/// <param name="Name">The name in the words of the user.</param>
/// <param name="Unit">The unit of the value.</param>
internal sealed record SystemMetricDefinition(SystemMetricGroup Group, string Name, SystemMetricUnit Unit);
