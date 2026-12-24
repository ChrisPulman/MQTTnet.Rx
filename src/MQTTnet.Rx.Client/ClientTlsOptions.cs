// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Collects the TLS settings that several helpers make for one client options builder.</summary>
internal static class ClientTlsOptions
{
    /// <summary>Holds the TLS settings of each client options builder.</summary>
    private static readonly ConditionalWeakTable<MqttClientOptionsBuilder, MqttClientTlsOptionsBuilder> Settings = [];

    /// <summary>Enables TLS and adds settings to the ones made before.</summary>
    /// <param name="builder">The client options builder.</param>
    /// <param name="configure">Changes the TLS settings.</param>
    /// <returns>The same client options builder.</returns>
    internal static MqttClientOptionsBuilder Configure(
        MqttClientOptionsBuilder builder,
        Action<MqttClientTlsOptionsBuilder> configure)
    {
        var settings = Settings.GetValue(builder, static _ => new MqttClientTlsOptionsBuilder().UseTls());
        configure(settings);
        return builder.WithTlsOptions(settings.Build());
    }
}
