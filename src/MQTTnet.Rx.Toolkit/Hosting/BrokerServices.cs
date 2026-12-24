// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Server;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.SystemTopics;
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Adds the features to the embedded broker that MQTTnet leaves to the application.</summary>
internal sealed class BrokerServices : IDisposable
{
    /// <summary>The longest delay between the expiry of a session or a retained message and its removal.</summary>
    internal static readonly TimeSpan ExpiryScanInterval = TimeSpan.FromSeconds(5);

    /// <summary>Stores the attached features.</summary>
    private readonly MultipleDisposable _features = [];

    /// <summary>Initializes a new instance of the <see cref="BrokerServices"/> class.</summary>
    /// <param name="server">The broker that is about to start.</param>
    /// <param name="settings">The settings of the broker.</param>
    /// <param name="outputs">The outputs of the session.</param>
    internal BrokerServices(MqttServer server, BrokerSettings settings, SessionOutputs outputs)
    {
        var timeProvider = outputs.TimeProvider;
        _features.Add(server.ValidatingConnection().SubscribePrimitives(args => Validate(args, settings.Credentials)));
        Monitor = new(server, timeProvider);
        _features.Add(Monitor);
        _features.Add(server.AdvertiseCapabilities(settings.Capabilities));
        _features.Add(server.EnforceExpiry(ExpiryScanInterval, timeProvider).SubscribePrimitives(expiry => outputs.Write(
            ToolkitLogLevel.Info,
            EmbeddedBrokerHost.LogSource,
            expiry.Kind == MqttExpiryKind.Session
                ? $"The session of {expiry.Name} has expired."
                : $"The retained message of {expiry.Name} has expired.")));
        if (settings.SystemTopicInterval is { } interval)
        {
            _features.Add(new SystemTopicPublisher(server, Monitor, interval, timeProvider, exception => outputs.Write(
                ToolkitLogLevel.Error,
                EmbeddedBrokerHost.LogSource,
                $"The system topics could not be published: {exception.Message}",
                exception)));
        }
    }

    /// <summary>Gets the monitor of the broker.</summary>
    internal BrokerMonitor Monitor { get; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _features.Dispose();

    /// <summary>Checks the credentials of a client and names a client that sends no identifier.</summary>
    /// <param name="args">The event data.</param>
    /// <param name="credentials">The required credentials, or null.</param>
    private static void Validate(ValidatingConnectionEventArgs args, BrokerCredentials? credentials)
    {
        if (string.IsNullOrEmpty(args.ClientId) && string.IsNullOrEmpty(args.AssignedClientIdentifier))
        {
            args.AssignedClientIdentifier = $"auto-{Guid.NewGuid():N}";
        }

        if (credentials?.Accepts(args.UserName, args.RawPassword) == false)
        {
            args.Reject(MqttConnectReasonCode.BadUserNameOrPassword);
        }
    }
}
