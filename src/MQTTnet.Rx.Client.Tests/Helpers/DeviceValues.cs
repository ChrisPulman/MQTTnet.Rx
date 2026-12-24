// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Creates device values of every type that the PLC drivers deliver.</summary>
public static class DeviceValues
{
    /// <summary>The name of the value whose type an application defines.</summary>
    public static readonly string CustomName = "custom";

    /// <summary>The name of the array whose element type an application defines.</summary>
    public static readonly string CustomArrayName = "customs";

    /// <summary>The number of minutes in the duration value.</summary>
    private const int Minutes = 90;

    /// <summary>A number with a fraction.</summary>
    private const double Fraction = 1234.5;

    /// <summary>Creates one value of each type.</summary>
    /// <returns>The values by name.</returns>
    public static Dictionary<string, object?> Create() => new()
    {
        ["bool"] = true,
        ["sbyte"] = sbyte.MinValue,
        ["byte"] = byte.MaxValue,
        ["short"] = short.MinValue,
        ["ushort"] = ushort.MaxValue,
        ["int"] = int.MinValue,
        ["uint"] = uint.MaxValue,
        ["long"] = long.MinValue,
        ["ulong"] = ulong.MaxValue,
        ["float"] = float.Epsilon,
        ["double"] = double.MaxValue,
        ["decimal"] = decimal.MaxValue,
        ["char"] = '+',
        ["string"] = "text \"quoted\" <\u00e9>",
        ["time"] = DateTime.UnixEpoch,
        ["offset"] = DateTimeOffset.UnixEpoch,
        ["duration"] = TimeSpan.FromMinutes(Minutes),
        ["key \"quoted\" <\u00e9>"] = null,
        ["bools"] = new[] { true, false },
        ["sbytes"] = new[] { sbyte.MinValue },
        ["bytes"] = new[] { byte.MinValue, byte.MaxValue },
        ["shorts"] = new[] { short.MinValue },
        ["ushorts"] = new[] { ushort.MaxValue },
        ["ints"] = new[] { int.MinValue },
        ["uints"] = new[] { uint.MaxValue },
        ["longs"] = new[] { long.MinValue },
        ["ulongs"] = new[] { ulong.MaxValue },
        ["floats"] = new[] { float.Epsilon },
        ["doubles"] = new[] { Fraction },
        ["strings"] = new[] { "one", null },
        ["times"] = new[] { DateTime.UnixEpoch },
        [CustomName] = new RecipeValue("Mix", [Minutes]),
        [CustomArrayName] = new[] { new RecipeValue("Mix", [Minutes]) },
    };
}
