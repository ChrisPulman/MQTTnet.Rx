// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Writes register and coil values as JSON arrays.</summary>
internal static class ModbusValueJson
{
    /// <summary>Writes register values as a JSON array of numbers.</summary>
    /// <param name="registers">The register values.</param>
    /// <returns>The JSON array.</returns>
    internal static string Serialize(ushort[] registers) => $"[{string.Join(',', registers)}]";

    /// <summary>Writes coil states as a JSON array of Boolean values.</summary>
    /// <param name="coils">The coil states.</param>
    /// <returns>The JSON array.</returns>
    internal static string Serialize(bool[] coils) =>
        $"[{string.Join(',', Array.ConvertAll(coils, static coil => coil ? "true" : "false"))}]";
}
