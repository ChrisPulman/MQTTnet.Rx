// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Limits the values that wait for an asynchronous observer.</summary>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="Capacity">The number of values that may wait, or <see langword="null"/> to accept a value only while the
/// observer is idle.</param>
/// <param name="OnRejected">Receives each value that is not accepted.</param>
internal sealed record BridgeLimit<T>(int? Capacity, Action<T>? OnRejected);
