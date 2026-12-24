// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Describes a retained message for display.</summary>
/// <param name="Topic">The topic.</param>
/// <param name="Size">The number of payload bytes.</param>
/// <param name="QualityOfService">The quality of service.</param>
/// <param name="Payload">The start of the payload.</param>
internal sealed record RetainedMessage(string Topic, int Size, MqttQualityOfServiceLevel QualityOfService, string Payload);
