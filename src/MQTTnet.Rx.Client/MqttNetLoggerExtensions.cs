// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Observes the diagnostic log of MQTTnet.</summary>
/// <remarks>
/// Pass the logger to <c>Create.MqttClient(logger)</c> or <c>Create.ResilientMqttClient(logger)</c>. MQTTnet writes
/// log messages only while somebody observes them.
/// </remarks>
public static class MqttNetLoggerExtensions
{
    /// <summary>Provides log sequences for the event logger of MQTTnet.</summary>
    /// <param name="logger">The logger.</param>
    extension(MqttNetEventLogger logger)
    {
        /// <summary>Observes all log messages.</summary>
        /// <returns>The log messages, one at a time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<MqttNetLogMessage> LogMessages() => logger.LogMessages(MqttNetLogLevel.Verbose);

        /// <summary>Observes the log messages of a level and above.</summary>
        /// <param name="minimumLevel">The lowest level to include.</param>
        /// <returns>The log messages, one at a time.</returns>
        public IObservable<MqttNetLogMessage> LogMessages(MqttNetLogLevel minimumLevel)
        {
            ArgumentNullException.ThrowIfNull(logger);

            // MQTTnet writes from several threads at the same time.
            return CreateObservable.FromEvent<MqttNetLogMessagePublishedEventArgs>(
                    handler => logger.LogMessagePublished += handler,
                    handler => logger.LogMessagePublished -= handler)
                .Where(args => args.LogMessage.Level >= minimumLevel)
                .Select(static args => args.LogMessage)
                .Synchronize();
        }

        /// <summary>Observes all log messages asynchronously.</summary>
        /// <returns>The log messages, one at a time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttNetLogMessage> ObserveLogMessages() =>
            logger.ObserveLogMessages(MqttNetLogLevel.Verbose);

        /// <summary>Observes the log messages of a level and above asynchronously.</summary>
        /// <param name="minimumLevel">The lowest level to include.</param>
        /// <returns>The log messages, one at a time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<MqttNetLogMessage> ObserveLogMessages(MqttNetLogLevel minimumLevel) =>
            logger.LogMessages(minimumLevel).ToSignal();
    }
}
