// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Hides the values of MQTT user properties whose names announce a secret.</summary>
internal static class SecretMask
{
    /// <summary>The text shown instead of a secret.</summary>
    internal const string Mask = "***";

    /// <summary>The name parts that announce a secret.</summary>
    private static readonly string[] SecretNames =
        ["password", "passwd", "pwd", "secret", "token", "apikey", "api-key", "api_key", "credential", "authorization", "authentication"];

    /// <summary>Gets the value of a user property that can be shown or exported.</summary>
    /// <param name="property">The user property.</param>
    /// <returns>The value, or the mask when the name announces a secret.</returns>
    internal static string GetValue(MqttUserPropertyValue property)
    {
        foreach (var name in SecretNames)
        {
            if (property.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                return Mask;
            }
        }

        return property.Value;
    }
}
