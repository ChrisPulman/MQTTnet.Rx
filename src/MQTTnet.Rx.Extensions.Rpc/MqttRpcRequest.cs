// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.Rpc.Reactive;
#else
namespace MQTTnet.Rx.Extensions.Rpc;
#endif

/// <summary>Represents an RPC request that a responder received.</summary>
/// <param name="MethodName">The RPC method name.</param>
/// <param name="Payload">The binary request payload.</param>
/// <param name="ResponseTopic">The topic that receives the response.</param>
/// <param name="CorrelationData">The data that is copied to the response, or <see langword="null"/>.</param>
[System.Diagnostics.DebuggerDisplay("MqttRpcRequest: {MethodName}")]
public sealed record MqttRpcRequest(string MethodName, byte[] Payload, string ResponseTopic, byte[]? CorrelationData);
