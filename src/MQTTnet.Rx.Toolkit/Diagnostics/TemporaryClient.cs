// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>A second client for tests and scans. It leaves the open connection, its session and its subscriptions alone.</summary>
internal sealed class TemporaryClient : IAsyncDisposable
{
    /// <summary>Initializes a new instance of the <see cref="TemporaryClient"/> class.</summary>
    /// <param name="options">The client options, which are changed so that the broker keeps no session and publishes no will message.</param>
    internal TemporaryClient(MqttClientOptions options)
    {
        options.CleanSession = true;
        options.SessionExpiryInterval = 0;
        options.WillTopic = null;
        Options = options;
    }

    /// <summary>Gets the client.</summary>
    internal IMqttClient Client { get; } = new MqttClientFactory().CreateMqttClient();

    /// <summary>Gets the client options.</summary>
    internal MqttClientOptions Options { get; }

    /// <summary>Disconnects and releases the client. A failure is ignored, because the connection is no longer needed.</summary>
    /// <returns>The asynchronous cleanup.</returns>
    public async ValueTask DisposeAsync()
    {
        using (Client)
        {
            _ = await Client.TryDisconnectAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Creates a client identifier that no other client uses. It fits into the limit of MQTT 3.1.</summary>
    /// <returns>The client identifier.</returns>
    internal static string CreateClientId()
    {
        const int randomDigits = 8;
        return $"rx-toolkit-{Guid.NewGuid().ToString("N")[..randomDigits]}";
    }
}
