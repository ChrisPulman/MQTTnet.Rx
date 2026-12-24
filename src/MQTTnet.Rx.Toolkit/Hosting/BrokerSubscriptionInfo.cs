// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Describes a subscription at the embedded broker.</summary>
/// <param name="ClientId">The client identifier.</param>
/// <param name="TopicFilter">The topic filter.</param>
/// <param name="QualityOfService">The highest quality of service of the delivered messages.</param>
/// <param name="Options">The MQTT 5 options that differ from their defaults.</param>
internal sealed record BrokerSubscriptionInfo(string ClientId, string TopicFilter, int QualityOfService, string Options);
