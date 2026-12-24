// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Server;

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Describes the running embedded broker.</summary>
/// <param name="Server">The started server. The session owns it and stops it.</param>
/// <param name="Options">The options used to start the server.</param>
/// <param name="StartedAt">The local time when the server started.</param>
internal sealed record EmbeddedBroker(MqttServer Server, EmbeddedBrokerOptions Options, DateTimeOffset StartedAt);
