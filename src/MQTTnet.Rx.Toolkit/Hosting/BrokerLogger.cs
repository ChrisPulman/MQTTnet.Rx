// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Writes the warnings and errors of the broker to the Toolkit log, such as failed TLS handshakes and failed saves.</summary>
/// <param name="outputs">The outputs of the session.</param>
internal sealed class BrokerLogger(SessionOutputs outputs) : IMqttNetLogger
{
    /// <inheritdoc/>
    public bool IsEnabled => true;

    /// <inheritdoc/>
    public void Publish(MqttNetLogLevel level, string source, string message, object[]? parameters, Exception? exception)
    {
        // MQTTnet writes several entries for each packet. Their texts are not needed, so they are not created.
        if (level < MqttNetLogLevel.Warning)
        {
            return;
        }

        var logLevel = level == MqttNetLogLevel.Error ? ToolkitLogLevel.Error : ToolkitLogLevel.Warning;
        var text = parameters is { Length: > 0 } ? string.Format(CultureInfo.InvariantCulture, message, parameters) : message;
        if (exception is null)
        {
            outputs.Write(logLevel, EmbeddedBrokerHost.LogSource, text);
            return;
        }

        outputs.Write(logLevel, EmbeddedBrokerHost.LogSource, $"{text}: {exception.GetBaseException().Message}", exception);
    }
}
