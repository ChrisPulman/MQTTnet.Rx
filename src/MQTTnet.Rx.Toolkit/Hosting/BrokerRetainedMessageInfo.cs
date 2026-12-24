// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Describes a message that the embedded broker sends to new subscribers.</summary>
/// <param name="Topic">The topic.</param>
/// <param name="Payload">The start of the payload.</param>
/// <param name="Size">The payload size in bytes.</param>
/// <param name="QualityOfService">The quality of service.</param>
internal sealed record BrokerRetainedMessageInfo(string Topic, string Payload, long Size, int QualityOfService);
