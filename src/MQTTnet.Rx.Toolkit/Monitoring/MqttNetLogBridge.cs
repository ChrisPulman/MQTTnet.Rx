// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Packets;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Writes the messages of MQTTnet to the log of the session without credentials.</summary>
/// <param name="outputs">The outputs of the session, which also hold the selected level.</param>
/// <param name="name">The source of the log entries.</param>
internal sealed class MqttNetLogBridge(SessionOutputs outputs, string name) : IMqttNetLogger
{
    /// <inheritdoc/>
    public bool IsEnabled => outputs.LibraryLogLevel != LibraryLogLevel.Off;

    /// <inheritdoc/>
    public void Publish(MqttNetLogLevel level, string source, string message, object[]? parameters, Exception? exception)
    {
        if ((int)level < (int)outputs.LibraryLogLevel)
        {
            return;
        }

        var entryLevel = level switch
        {
            MqttNetLogLevel.Verbose => ToolkitLogLevel.Trace,
            MqttNetLogLevel.Info => ToolkitLogLevel.Info,
            MqttNetLogLevel.Warning => ToolkitLogLevel.Warning,
            _ => ToolkitLogLevel.Error,
        };
        var text = $"{source}: {Format(message, parameters ?? [])}";
        if (exception is null)
        {
            outputs.Write(entryLevel, name, text);
            return;
        }

        outputs.Write(entryLevel, name, $"{text}: {exception.GetBaseException().Message}", exception);
    }

    /// <summary>Inserts the values into a message.</summary>
    /// <param name="message">The message with numbered placeholders.</param>
    /// <param name="parameters">The values.</param>
    /// <returns>The complete message, or the message with its placeholders when these are not valid.</returns>
    private static string Format(string message, object[] parameters)
    {
        // A message without values can contain braces.
        if (parameters.Length == 0)
        {
            return message;
        }

        try
        {
            return string.Format(CultureInfo.InvariantCulture, message, Array.ConvertAll(parameters, Describe));
        }
        catch (FormatException)
        {
            return message;
        }
    }

    /// <summary>Removes the credentials from a value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The value, or its description without credentials.</returns>
    private static object? Describe(object? value) => value switch
    {
        MqttPacket packet => MqttPacketCredentials.Describe(packet, false),
        MqttClientWebSocketOptions options => DescribeAddress(options.Uri),
        _ => value,
    };

    /// <summary>Removes the user information and the query from an address, because both can contain credentials.</summary>
    /// <param name="address">The address.</param>
    /// <returns>The scheme, the host, the port and the path.</returns>
    private static string DescribeAddress(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
            ? uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped)
            : "an invalid address";
}
