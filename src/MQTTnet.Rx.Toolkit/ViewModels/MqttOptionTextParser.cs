// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Parses the multi-value text fields of the connection editors.</summary>
internal static class MqttOptionTextParser
{
    /// <summary>Removes surrounding spaces and empty items.</summary>
    private const StringSplitOptions SplitOptions = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;

    /// <summary>Parses cookies such as <c>session=abc; mode=test</c>.</summary>
    /// <param name="value">The cookies, separated by semicolons or line breaks.</param>
    /// <param name="uri">The address that receives the cookies.</param>
    /// <returns>The cookies. Items without a name or a value separator are omitted.</returns>
    internal static CookieContainer ParseCookies(string value, Uri uri)
    {
        var container = new CookieContainer();
        foreach (var item in SplitEntries(value))
        {
            var separator = item.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0)
            {
                container.Add(uri, new Cookie(item[..separator].Trim(), item[(separator + 1)..].Trim()));
            }
        }

        return container;
    }

    /// <summary>Parses request headers such as <c>Name: value</c>.</summary>
    /// <param name="value">The headers, separated by line breaks.</param>
    /// <returns>The headers. A repeated name replaces the earlier value.</returns>
    internal static Dictionary<string, string> ParseHeaders(string value)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in value.Split(['\r', '\n'], SplitOptions))
        {
            var separator = line.IndexOf(':', StringComparison.Ordinal);
            if (separator > 0)
            {
                result[line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }
        }

        return result;
    }

    /// <summary>Splits text whose items can contain commas, such as file paths and regular expressions.</summary>
    /// <param name="value">The items, separated by semicolons or line breaks.</param>
    /// <returns>The items without surrounding spaces.</returns>
    internal static List<string> SplitEntries(string value) => [.. value.Split([';', '\r', '\n'], SplitOptions)];

    /// <summary>Splits a list of names.</summary>
    /// <param name="value">The names, separated by commas, semicolons or line breaks.</param>
    /// <returns>The names without surrounding spaces.</returns>
    internal static List<string> SplitList(string value) => [.. value.Split([';', ',', '\r', '\n'], SplitOptions)];
}
