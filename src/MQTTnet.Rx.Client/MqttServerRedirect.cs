// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Describes the request of an MQTT 5 server to use another server.</summary>
/// <param name="ServerReference">The other server, usually a host name with an optional port, or <see langword="null"/>
/// when the server did not name one.</param>
/// <param name="IsPermanent">Whether the client should always use the other server from now on.</param>
[System.Diagnostics.DebuggerDisplay("MqttServerRedirect: {ServerReference}")]
public sealed record MqttServerRedirect(string? ServerReference, bool IsPermanent);
