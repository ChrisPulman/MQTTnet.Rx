// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
namespace MQTTnet.Rx.Extensions.Rpc;
#endif

/// <summary>Reports how a responder handled an RPC request.</summary>
/// <param name="Request">The handled request.</param>
/// <param name="Failure">
/// The reason why no response was sent, or <see langword="null"/> when the response was sent. RPC over MQTT has no error
/// response, so the requester of a failed request runs into its timeout.
/// </param>
[System.Diagnostics.DebuggerDisplay("MqttRpcHandledRequest: {Request}")]
public sealed record MqttRpcHandledRequest(MqttRpcRequest Request, Exception? Failure);
