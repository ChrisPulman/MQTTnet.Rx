// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides extensions for configuring MQTT clients and resilient MQTT client options.</summary>
public static class CreateExtensions
{
    /// <summary>Provides configuration extensions for synchronous MQTT client sequences.</summary>
    /// <param name="client">The MQTT client sequence to configure.</param>
    extension(IObservable<IMqttClient> client)
    {
        /// <summary>Configures and connects each MQTT client in the sequence.</summary>
        /// <param name="optionsBuilder">A delegate that configures the MQTT client options using the provided options
        /// builder. This delegate is invoked for each subscription.</param>
        /// <returns>An observable sequence of MQTT clients that are connected using the specified options.</returns>
        /// <remarks>A client that is already connected is emitted immediately. The sequence fails with a
        /// <see cref="MqttClientConnectRejectedException"/> when the broker refuses the connection, with an
        /// <see cref="Exceptions.MqttCommunicationTimedOutException"/> when the broker does not answer within
        /// <see cref="MqttClientOptions.Timeout"/>, and with the error of the client in all other cases.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IMqttClient> WithClientOptions(
            Action<MqttClientOptionsBuilder> optionsBuilder) =>
            Signal.Create<IMqttClient>(observer =>
            {
                var builder = Create.MqttFactory.CreateClientOptionsBuilder();
                optionsBuilder(builder);
                return Connect(client, builder.Build).Subscribe(observer);
            });

        /// <summary>Connects each MQTT client in the sequence with prepared options.</summary>
        /// <param name="options">The options used to connect every client.</param>
        /// <returns>An observable sequence of MQTT clients that are connected using the specified options.</returns>
        /// <remarks>A client that is already connected is emitted immediately. The sequence fails with a
        /// <see cref="MqttClientConnectRejectedException"/> when the broker refuses the connection, with an
        /// <see cref="Exceptions.MqttCommunicationTimedOutException"/> when the broker does not answer within
        /// <see cref="MqttClientOptions.Timeout"/>, and with the error of the client in all other cases.</remarks>
        public IObservable<IMqttClient> WithClientOptions(MqttClientOptions options)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(options);

            return Connect(client, () => options);
        }
    }

    /// <summary>Provides configuration extensions for synchronous resilient MQTT client sequences.</summary>
    /// <param name="client">The resilient MQTT client sequence to configure.</param>
    extension(IObservable<IResilientMqttClient> client)
    {
        /// <summary>Configures and starts each resilient MQTT client in the sequence.</summary>
        /// <param name="optionsBuilder">A delegate that configures the options for each resilient MQTT client using a
        /// ResilientMqttClientOptionsBuilder.</param>
        /// <returns>An observable sequence of resilient MQTT clients that have been configured with the specified
        /// options and started if necessary.</returns>
        /// <remarks>If a client in the sequence is not started, this method starts it with the configured options
        /// before emitting it to observers. Clients that are already started are emitted immediately without
        /// reconfiguration. The sequence fails when a client cannot be started.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IResilientMqttClient> WithResilientClientOptions(
            Action<ResilientMqttClientOptionsBuilder> optionsBuilder) =>
            Signal.Create<IResilientMqttClient>(observer =>
            {
                var options = Create.MqttFactory.CreateResilientClientOptionsBuilder();
                optionsBuilder(options);
                return client
                    .SelectMany(c =>
                        c.IsStarted
                            ? Signal.Emit(c)
                            : Signal.FromAsync(async () =>
                            {
                                await c.StartAsync(options.Build()).ConfigureAwait(false);
                                return c;
                            }))
                    .Subscribe(observer);
            });
    }

    /// <summary>Provides configuration extensions for asynchronous MQTT client sequences.</summary>
    /// <param name="client">The asynchronous MQTT client sequence to configure.</param>
    extension(IObservableAsync<IMqttClient> client)
    {
        /// <summary>Configures and connects each MQTT client in the asynchronous sequence.</summary>
        /// <param name="optionsBuilder">A delegate that configures the MQTT client options using the provided options
        /// builder.</param>
        /// <returns>An asynchronous observable sequence of configured and connected MQTT clients.</returns>
        /// <remarks>The sequence reports a <see cref="MqttClientConnectRejectedException"/> when the broker refuses
        /// the connection, an <see cref="Exceptions.MqttCommunicationTimedOutException"/> when the broker does not
        /// answer within <see cref="MqttClientOptions.Timeout"/>, and the error of the client in all other
        /// cases.</remarks>
        public IObservableAsync<IMqttClient> WithClientOptions(
            Action<MqttClientOptionsBuilder> optionsBuilder)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(optionsBuilder);

            var builder = Create.MqttFactory.CreateClientOptionsBuilder();
            optionsBuilder(builder);
            return Connect(client, builder.Build);
        }

        /// <summary>Connects each MQTT client in the asynchronous sequence with prepared options.</summary>
        /// <param name="options">The options used to connect every client.</param>
        /// <returns>An asynchronous observable sequence of connected MQTT clients.</returns>
        /// <remarks>The sequence reports a <see cref="MqttClientConnectRejectedException"/> when the broker refuses
        /// the connection, an <see cref="Exceptions.MqttCommunicationTimedOutException"/> when the broker does not
        /// answer within <see cref="MqttClientOptions.Timeout"/>, and the error of the client in all other
        /// cases.</remarks>
        public IObservableAsync<IMqttClient> WithClientOptions(MqttClientOptions options)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(options);

            return Connect(client, () => options);
        }
    }

    /// <summary>Provides configuration extensions for asynchronous resilient MQTT client sequences.</summary>
    /// <param name="client">The asynchronous resilient MQTT client sequence to configure.</param>
    extension(IObservableAsync<IResilientMqttClient> client)
    {
        /// <summary>Configures and starts each resilient MQTT client in the asynchronous sequence.</summary>
        /// <param name="optionsBuilder">A delegate that configures each resilient client instance.</param>
        /// <returns>An asynchronous observable sequence of configured resilient MQTT clients.</returns>
        public IObservableAsync<IResilientMqttClient> WithResilientClientOptions(
            Action<ResilientMqttClientOptionsBuilder> optionsBuilder)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(optionsBuilder);

            var options = Create.MqttFactory.CreateResilientClientOptionsBuilder();
            optionsBuilder(options);

            return client.Select(
                async (c, cancellationToken) =>
                {
                    if (!c.IsStarted)
                    {
                        await c.StartAsync(options.Build(), cancellationToken).ConfigureAwait(false);
                    }

                    return c;
                });
        }
    }

    /// <summary>Provides factory extensions for MQTT client creation.</summary>
    /// <param name="factory">The MQTT client factory that creates the options builder.</param>
    extension(MqttClientFactory factory)
    {
        /// <summary>Creates an options builder for a resilient MQTT client.</summary>
        /// <returns>A new ResilientMqttClientOptionsBuilder instance for configuring resilient MQTT client
        /// options.</returns>
        /// <remarks>This extension method provides a convenient way to obtain a ResilientMqttClientOptionsBuilder
        /// from an MqttClientFactory. The returned builder can be used to configure advanced options for resilient MQTT
        /// client connections.</remarks>
        public ResilientMqttClientOptionsBuilder CreateResilientClientOptionsBuilder()
        {
            ArgumentNullException.ThrowIfNull(factory);
            return new();
        }
    }

    /// <summary>Provides configuration extensions for resilient MQTT client options builders.</summary>
    /// <param name="builder">The resilient MQTT client options builder to configure.</param>
    extension(ResilientMqttClientOptionsBuilder builder)
    {
        /// <summary>Configures the underlying MQTT client options using the specified builder action.</summary>
        /// <param name="clientBuilder">An action that configures the MQTT client options using the provided <see
        /// cref="MqttClientOptionsBuilder"/>.
        /// Cannot be null.</param>
        /// <returns>The same <see cref="ResilientMqttClientOptionsBuilder"/> instance for method chaining.</returns>
        /// <remarks>Use this method to customize MQTT client connection settings, such as credentials, endpoints,
        /// or protocol options, before building the resilient client.</remarks>
        public ResilientMqttClientOptionsBuilder WithClientOptions(
            Action<MqttClientOptionsBuilder> clientBuilder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(clientBuilder);

            var optionsBuilder = Create.MqttFactory.CreateClientOptionsBuilder();
            clientBuilder(optionsBuilder);
            _ = builder.WithClientOptions(optionsBuilder);
            return builder;
        }
    }

    /// <summary>Connects every client that is not connected yet.</summary>
    /// <param name="clients">The clients to connect.</param>
    /// <param name="options">Gets the connection options.</param>
    /// <returns>The connected clients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<IMqttClient> Connect(
        IObservable<IMqttClient> clients,
        Func<MqttClientOptions> options) =>
        clients.SelectMany(client =>
            client.IsConnected
                ? Signal.Emit(client)
                : Signal.FromAsync(async cancellationToken =>
                {
                    await MqttClientConnector.EnsureConnectedAsync(client, options(), cancellationToken).ConfigureAwait(false);
                    return client;
                }));

    /// <summary>Connects every client that is not connected yet.</summary>
    /// <param name="clients">The clients to connect.</param>
    /// <param name="options">Gets the connection options.</param>
    /// <returns>The connected clients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservableAsync<IMqttClient> Connect(
        IObservableAsync<IMqttClient> clients,
        Func<MqttClientOptions> options) =>
        clients.Select(
            async (client, cancellationToken) =>
            {
                if (!client.IsConnected)
                {
                    await MqttClientConnector.EnsureConnectedAsync(client, options(), cancellationToken).ConfigureAwait(false);
                }

                return client;
            });
}
