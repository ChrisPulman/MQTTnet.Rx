// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Provides JSON metadata for the values read from Modbus registers and coils.</summary>
[JsonSerializable(typeof(bool[]))]
[JsonSerializable(typeof(ushort[]))]
internal sealed partial class ModbusJsonContext : JsonSerializerContext;
