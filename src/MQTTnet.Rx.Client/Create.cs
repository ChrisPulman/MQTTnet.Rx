// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
using MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
using MQTTnet.Rx.Client.ResilientClient.Internal;
#endif
using MQTTnet.Adapter;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.LowLevelClient;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides factory methods for creating MQTT clients and related options.</summary>
/// <remarks>The Create class offers static members to facilitate the creation and configuration of MQTT clients,
/// resilient clients, and their associated options builders. It is intended to simplify the setup and management of
/// MQTT client instances in applications that use reactive programming patterns. All members are thread-safe and
/// designed for use in multi-threaded environments.</remarks>
public static class Create
{
    /// <summary>Stores the current MQTT client factory.</summary>
    private static MqttClientFactory _mqttFactory = new();

    /// <summary>Gets the default factory instance for creating MQTT clients.</summary>
    /// <remarks>Use this property to obtain a shared instance of the MQTT client factory when creating new
    /// MQTT client connections. The returned factory is thread-safe and intended for reuse throughout the
    /// application.</remarks>
    public static MqttClientFactory MqttFactory => Volatile.Read(ref _mqttFactory);

    /// <summary>Sets the global MQTT client factory instance to use for creating MQTT clients.</summary>
    /// <param name="mqttFactory">The MQTT client factory to be used for subsequent client creation. Cannot be
    /// null.</param>
    /// <remarks>Use this method to replace the default MQTT client factory with a custom implementation. This
    /// affects all future MQTT client creation operations that rely on the global factory instance.</remarks>
    public static void NewMqttFactory(MqttClientFactory mqttFactory)
    {
        ArgumentNullException.ThrowIfNull(mqttFactory);
        _ = Interlocked.Exchange(ref _mqttFactory, mqttFactory);
    }

    /// <summary>Creates an observable sequence that provides a shared instance of an MQTT client.</summary>
    /// <returns>An observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    /// <remarks>The returned observable shares a single underlying MQTT client instance among all
    /// subscribers. The client is disposed automatically when the last subscription is disposed. Subscribers should not
    /// dispose the client directly. The observable sequence will retry on errors, resubscribing as needed.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<IMqttClient> MqttClient() =>
        CreateMqttClientObservable(static factory => factory.CreateMqttClient());

    /// <summary>Creates an observable sequence that provides a shared MQTT client using a logger.</summary>
    /// <param name="logger">The MQTTnet logger used by the created client.</param>
    /// <returns>An observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    public static IObservable<IMqttClient> MqttClient(IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        return CreateMqttClientObservable(factory => factory.CreateMqttClient(logger));
    }

    /// <summary>Creates an observable sequence that provides a shared MQTT client using an adapter factory.</summary>
    /// <param name="clientAdapterFactory">The client adapter factory used by the created client.</param>
    /// <returns>An observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    public static IObservable<IMqttClient> MqttClient(IMqttClientAdapterFactory clientAdapterFactory)
    {
        ArgumentNullException.ThrowIfNull(clientAdapterFactory);
        return CreateMqttClientObservable(factory => factory.CreateMqttClient(clientAdapterFactory));
    }

    /// <summary>Creates an observable sequence that provides a shared MQTT client using a logger and adapter factory.</summary>
    /// <param name="logger">The MQTTnet logger used by the created client.</param>
    /// <param name="clientAdapterFactory">The client adapter factory used by the created client.</param>
    /// <returns>An observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    public static IObservable<IMqttClient> MqttClient(
        IMqttNetLogger logger,
        IMqttClientAdapterFactory clientAdapterFactory)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(clientAdapterFactory);
        return CreateMqttClientObservable(factory => factory.CreateMqttClient(logger, clientAdapterFactory));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared MQTT client.</summary>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<IMqttClient> MqttClientSignal() =>
        CreateMqttClientSignal(static factory => factory.CreateMqttClient());

    /// <summary>Creates an asynchronous observable sequence that provides a shared MQTT client using a logger.</summary>
    /// <param name="logger">The MQTTnet logger used by the created client.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    public static IObservableAsync<IMqttClient> MqttClientSignal(IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        return CreateMqttClientSignal(factory => factory.CreateMqttClient(logger));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared MQTT client using an adapter factory.</summary>
    /// <param name="clientAdapterFactory">The client adapter factory used by the created client.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    public static IObservableAsync<IMqttClient> MqttClientSignal(IMqttClientAdapterFactory clientAdapterFactory)
    {
        ArgumentNullException.ThrowIfNull(clientAdapterFactory);
        return CreateMqttClientSignal(factory => factory.CreateMqttClient(clientAdapterFactory));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared MQTT client using a logger and adapter factory.</summary>
    /// <param name="logger">The MQTTnet logger used by the created client.</param>
    /// <param name="clientAdapterFactory">The client adapter factory used by the created client.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    public static IObservableAsync<IMqttClient> MqttClientSignal(
        IMqttNetLogger logger,
        IMqttClientAdapterFactory clientAdapterFactory)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(clientAdapterFactory);
        return CreateMqttClientSignal(factory => factory.CreateMqttClient(logger, clientAdapterFactory));
    }

    /// <summary>Creates an observable sequence that provides a shared low-level MQTT client.</summary>
    /// <returns>An observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<ILowLevelMqttClient> LowLevelMqttClient() =>
        CreateLowLevelMqttClientObservable(static factory => factory.CreateLowLevelMqttClient());

    /// <summary>Creates an observable sequence that provides a shared low-level MQTT client using a logger.</summary>
    /// <param name="logger">The MQTTnet logger used by the created client.</param>
    /// <returns>An observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    public static IObservable<ILowLevelMqttClient> LowLevelMqttClient(IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        return CreateLowLevelMqttClientObservable(factory => factory.CreateLowLevelMqttClient(logger));
    }

    /// <summary>Creates an observable sequence that provides a shared low-level MQTT client using an adapter factory.</summary>
    /// <param name="clientAdapterFactory">The client adapter factory used by the created client.</param>
    /// <returns>An observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    public static IObservable<ILowLevelMqttClient> LowLevelMqttClient(
        IMqttClientAdapterFactory clientAdapterFactory)
    {
        ArgumentNullException.ThrowIfNull(clientAdapterFactory);
        return CreateLowLevelMqttClientObservable(factory => factory.CreateLowLevelMqttClient(clientAdapterFactory));
    }

    /// <summary>Creates an observable sequence that provides a shared low-level MQTT client using a logger and adapter factory.</summary>
    /// <param name="logger">The MQTTnet logger used by the created client.</param>
    /// <param name="clientAdapterFactory">The client adapter factory used by the created client.</param>
    /// <returns>An observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    public static IObservable<ILowLevelMqttClient> LowLevelMqttClient(
        IMqttNetLogger logger,
        IMqttClientAdapterFactory clientAdapterFactory)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(clientAdapterFactory);
        return CreateLowLevelMqttClientObservable(
            factory => factory.CreateLowLevelMqttClient(logger, clientAdapterFactory));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared low-level MQTT client.</summary>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<ILowLevelMqttClient> LowLevelMqttClientSignal() =>
        CreateLowLevelMqttClientSignal(static factory => factory.CreateLowLevelMqttClient());

    /// <summary>Creates an asynchronous observable sequence that provides a shared low-level MQTT client using a logger.</summary>
    /// <param name="logger">The MQTTnet logger used by the created client.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    public static IObservableAsync<ILowLevelMqttClient> LowLevelMqttClientSignal(IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        return CreateLowLevelMqttClientSignal(factory => factory.CreateLowLevelMqttClient(logger));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared low-level MQTT client using an adapter factory.</summary>
    /// <param name="clientAdapterFactory">The client adapter factory used by the created client.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    public static IObservableAsync<ILowLevelMqttClient> LowLevelMqttClientSignal(
        IMqttClientAdapterFactory clientAdapterFactory)
    {
        ArgumentNullException.ThrowIfNull(clientAdapterFactory);
        return CreateLowLevelMqttClientSignal(factory => factory.CreateLowLevelMqttClient(clientAdapterFactory));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared low-level MQTT client using a logger and adapter factory.</summary>
    /// <param name="logger">The MQTTnet logger used by the created client.</param>
    /// <param name="clientAdapterFactory">The client adapter factory used by the created client.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    public static IObservableAsync<ILowLevelMqttClient> LowLevelMqttClientSignal(
        IMqttNetLogger logger,
        IMqttClientAdapterFactory clientAdapterFactory)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(clientAdapterFactory);
        return CreateLowLevelMqttClientSignal(
            factory => factory.CreateLowLevelMqttClient(logger, clientAdapterFactory));
    }

    /// <summary>Creates an observable sequence that provides a shared resilient MQTT client.</summary>
    /// <returns>An observable sequence that emits a single instance of an <see cref="IResilientMqttClient"/>. The
    /// client is
    /// disposed when all subscriptions are disposed.</returns>
    /// <remarks>The returned observable ensures that the underlying MQTT client is shared among all
    /// subscribers and is disposed only when the last subscription is disposed. If a subscriber unsubscribes and then
    /// resubscribes, a new subscription will reuse the same client instance as long as at least one subscription
    /// remains active. The observable automatically retries on errors, providing resilience against transient
    /// failures.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<IResilientMqttClient> ResilientMqttClient() =>
        CreateResilientMqttClientObservable(static () => CreateResilientMqttClient(MqttFactory));

    /// <summary>Creates an observable sequence that provides a shared resilient MQTT client using a logger.</summary>
    /// <param name="logger">The MQTTnet logger used by the resilient client and its internal client.</param>
    /// <returns>An observable sequence that emits a shared <see cref="IResilientMqttClient"/> instance.</returns>
    public static IObservable<IResilientMqttClient> ResilientMqttClient(IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        return CreateResilientMqttClientObservable(() => CreateResilientMqttClient(MqttFactory, logger));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared resilient MQTT client.</summary>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="IResilientMqttClient"/>
    /// instance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<IResilientMqttClient> ResilientMqttClientSignal() =>
        CreateResilientMqttClientSignal(static () => CreateResilientMqttClient(MqttFactory));

    /// <summary>Creates an asynchronous observable sequence that provides a shared resilient MQTT client using a logger.</summary>
    /// <param name="logger">The MQTTnet logger used by the resilient client and its internal client.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="IResilientMqttClient"/>
    /// instance.</returns>
    public static IObservableAsync<IResilientMqttClient> ResilientMqttClientSignal(IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        return CreateResilientMqttClientSignal(() => CreateResilientMqttClient(MqttFactory, logger));
    }

    /// <summary>Configures MQTT clients in an observable sequence with the specified options.</summary>
    /// <param name="client">The MQTT client sequence to configure.</param>
    /// <param name="optionsBuilder">The action used to configure the MQTT client options.</param>
    /// <returns>An observable sequence of configured MQTT clients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<IMqttClient> WithClientOptions(
        IObservable<IMqttClient> client,
        Action<MqttClientOptionsBuilder> optionsBuilder) => CreateExtensions.WithClientOptions(client, optionsBuilder);

    /// <summary>Configures MQTT clients in an asynchronous observable sequence with the specified options.</summary>
    /// <param name="client">The asynchronous MQTT client sequence to configure.</param>
    /// <param name="optionsBuilder">The action used to configure the MQTT client options.</param>
    /// <returns>An asynchronous observable sequence of configured MQTT clients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<IMqttClient> WithClientOptions(
        IObservableAsync<IMqttClient> client,
        Action<MqttClientOptionsBuilder> optionsBuilder) => CreateExtensions.WithClientOptions(client, optionsBuilder);

    /// <summary>Connects MQTT clients in an observable sequence with prepared options.</summary>
    /// <param name="client">The MQTT client sequence to connect.</param>
    /// <param name="options">The options used to connect every client.</param>
    /// <returns>An observable sequence of connected MQTT clients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<IMqttClient> WithClientOptions(
        IObservable<IMqttClient> client,
        MqttClientOptions options) => CreateExtensions.WithClientOptions(client, options);

    /// <summary>Connects MQTT clients in an asynchronous observable sequence with prepared options.</summary>
    /// <param name="client">The asynchronous MQTT client sequence to connect.</param>
    /// <param name="options">The options used to connect every client.</param>
    /// <returns>An asynchronous observable sequence of connected MQTT clients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<IMqttClient> WithClientOptions(
        IObservableAsync<IMqttClient> client,
        MqttClientOptions options) => CreateExtensions.WithClientOptions(client, options);

    /// <summary>Configures a resilient MQTT client options builder with MQTT client options.</summary>
    /// <param name="builder">The resilient MQTT client options builder to configure.</param>
    /// <param name="clientBuilder">The action used to configure MQTT client options.</param>
    /// <returns>The configured resilient MQTT client options builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ResilientMqttClientOptionsBuilder WithClientOptions(
        ResilientMqttClientOptionsBuilder builder,
        Action<MqttClientOptionsBuilder> clientBuilder) => CreateExtensions.WithClientOptions(builder, clientBuilder);

    /// <summary>Configures resilient MQTT clients in an observable sequence with the specified options.</summary>
    /// <param name="client">The resilient MQTT client sequence to configure.</param>
    /// <param name="optionsBuilder">The action used to configure resilient MQTT client options.</param>
    /// <returns>An observable sequence of configured resilient MQTT clients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<IResilientMqttClient> WithResilientClientOptions(
        IObservable<IResilientMqttClient> client,
        Action<ResilientMqttClientOptionsBuilder> optionsBuilder) =>
        CreateExtensions.WithResilientClientOptions(client, optionsBuilder);

    /// <summary>Configures resilient MQTT client signals with the specified options.</summary>
    /// <param name="client">The asynchronous resilient MQTT client sequence to configure.</param>
    /// <param name="optionsBuilder">The action used to configure resilient MQTT client options.</param>
    /// <returns>An asynchronous observable sequence of configured resilient MQTT clients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<IResilientMqttClient> WithResilientClientOptions(
        IObservableAsync<IResilientMqttClient> client,
        Action<ResilientMqttClientOptionsBuilder> optionsBuilder) =>
        CreateExtensions.WithResilientClientOptions(client, optionsBuilder);

    /// <summary>Creates a resilient MQTT client options builder.</summary>
    /// <param name="factory">The MQTT client factory.</param>
    /// <returns>A new resilient MQTT client options builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ResilientMqttClientOptionsBuilder CreateResilientClientOptionsBuilder(
        MqttClientFactory factory) => CreateExtensions.CreateResilientClientOptionsBuilder(factory);

    /// <summary>Notifies an asynchronous observer and releases a rejected client lease.</summary>
    /// <typeparam name="T">The client type.</typeparam>
    /// <param name="observer">The receiving observer.</param>
    /// <param name="lease">The acquired client lease.</param>
    /// <param name="cancellationToken">Cancels notification.</param>
    /// <returns>The accepted lease.</returns>
    internal static async ValueTask<SharedClientLifetime<T>.ClientLease> NotifyObserverAsync<T>(
        IObserverAsync<T> observer,
        SharedClientLifetime<T>.ClientLease lease,
        CancellationToken cancellationToken)
        where T : class, IDisposable
    {
        try
        {
            await observer.OnNextAsync(lease.Client, cancellationToken).ConfigureAwait(false);
            return lease;
        }
        catch
        {
            lease.Release();
            throw;
        }
    }

    /// <summary>Creates the lifetime of an MQTT client that leaves the broker before its disposal.</summary>
    /// <param name="clientFactory">Creates the client from the current MQTT factory.</param>
    /// <returns>The shared lifetime.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static SharedClientLifetime<IMqttClient> CreateMqttClientLifetime(
        Func<MqttClientFactory, IMqttClient> clientFactory) =>
        new(() => clientFactory(MqttFactory).UseServerKeepAlive(), ClientShutdown.DisconnectAsync);

    /// <summary>Creates an observable sequence that provides a shared resilient MQTT client.</summary>
    /// <param name="clientFactory">Creates the client.</param>
    /// <returns>An observable sequence that emits a shared <see cref="IResilientMqttClient"/> instance.</returns>
    private static IObservable<IResilientMqttClient> CreateResilientMqttClientObservable(
        Func<IResilientMqttClient> clientFactory)
    {
        var lifetime = new SharedClientLifetime<IResilientMqttClient>(clientFactory, ClientShutdown.StopAsync);
        return CreateObservable.RetryForever(
            Signal.Create<IResilientMqttClient>(observer =>
            {
                var lease = lifetime.Acquire();
                return NotifyObserver(observer, lease);
            }));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared resilient MQTT client.</summary>
    /// <param name="clientFactory">Creates the client.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="IResilientMqttClient"/>
    /// instance.</returns>
    private static IObservableAsync<IResilientMqttClient> CreateResilientMqttClientSignal(
        Func<IResilientMqttClient> clientFactory)
    {
        var lifetime = new SharedClientLifetime<IResilientMqttClient>(clientFactory, ClientShutdown.StopAsync);
        return SignalAsync
            .Create<IResilientMqttClient>(
                async (observer, cancellationToken) =>
                {
                    var lease = lifetime.Acquire();
                    return await NotifyObserverAsync(observer, lease, cancellationToken).ConfigureAwait(false);
                })
            .Retry();
    }

    /// <summary>Creates a resilient MQTT client that writes to a logger.</summary>
    /// <param name="factory">The factory used to create the internal MQTT client.</param>
    /// <param name="logger">The logger used by both clients.</param>
    /// <returns>A new resilient MQTT client.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ResilientMqttClient CreateResilientMqttClient(MqttClientFactory factory, IMqttNetLogger logger) =>
        new(factory.CreateMqttClient(logger), logger);

    /// <summary>Creates a resilient MQTT client using the supplied factory and optional existing MQTT client.</summary>
    /// <param name="factory">The factory used to create the MQTT client when one is not supplied.</param>
    /// <returns>A new resilient MQTT client.</returns>
    private static ResilientMqttClient CreateResilientMqttClient(MqttClientFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return new(factory.CreateMqttClient(), factory.DefaultLogger);
    }

    /// <summary>Creates an observable sequence that provides a shared MQTT client from a factory callback.</summary>
    /// <param name="clientFactory">Creates the client from the current MQTT factory.</param>
    /// <returns>An observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    private static IObservable<IMqttClient> CreateMqttClientObservable(
        Func<MqttClientFactory, IMqttClient> clientFactory)
    {
        var lifetime = CreateMqttClientLifetime(clientFactory);
        return CreateObservable.RetryForever(
            Signal.Create<IMqttClient>(observer =>
            {
                var lease = lifetime.Acquire();
                return NotifyObserver(observer, lease);
            }));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared MQTT client from a factory callback.</summary>
    /// <param name="clientFactory">Creates the client from the current MQTT factory.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="IMqttClient"/> instance.</returns>
    private static IObservableAsync<IMqttClient> CreateMqttClientSignal(
        Func<MqttClientFactory, IMqttClient> clientFactory)
    {
        var lifetime = CreateMqttClientLifetime(clientFactory);
        return SignalAsync
            .Create<IMqttClient>(
                async (observer, cancellationToken) =>
                {
                    var lease = lifetime.Acquire();
                    return await NotifyObserverAsync(observer, lease, cancellationToken).ConfigureAwait(false);
                })
            .Retry();
    }

    /// <summary>Creates an observable sequence that provides a shared low-level MQTT client from a factory callback.</summary>
    /// <param name="clientFactory">Creates the low-level client from the current MQTT factory.</param>
    /// <returns>An observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    private static IObservable<ILowLevelMqttClient> CreateLowLevelMqttClientObservable(
        Func<MqttClientFactory, ILowLevelMqttClient> clientFactory)
    {
        var lifetime = new SharedClientLifetime<ILowLevelMqttClient>(() => clientFactory(MqttFactory));
        return CreateObservable.RetryForever(
            Signal.Create<ILowLevelMqttClient>(observer =>
            {
                var lease = lifetime.Acquire();
                return NotifyObserver(observer, lease);
            }));
    }

    /// <summary>Creates an asynchronous observable sequence that provides a shared low-level MQTT client from a factory callback.</summary>
    /// <param name="clientFactory">Creates the low-level client from the current MQTT factory.</param>
    /// <returns>An asynchronous observable sequence that emits a shared <see cref="ILowLevelMqttClient"/> instance.</returns>
    private static IObservableAsync<ILowLevelMqttClient> CreateLowLevelMqttClientSignal(
        Func<MqttClientFactory, ILowLevelMqttClient> clientFactory)
    {
        var lifetime = new SharedClientLifetime<ILowLevelMqttClient>(() => clientFactory(MqttFactory));
        return SignalAsync
            .Create<ILowLevelMqttClient>(
                async (observer, cancellationToken) =>
                {
                    var lease = lifetime.Acquire();
                    return await NotifyObserverAsync(observer, lease, cancellationToken).ConfigureAwait(false);
                })
            .Retry();
    }

    /// <summary>Notifies a synchronous observer and releases a rejected client lease.</summary>
    /// <typeparam name="T">The client type.</typeparam>
    /// <param name="observer">The receiving observer.</param>
    /// <param name="lease">The acquired client lease.</param>
    /// <returns>The accepted lease.</returns>
    private static SharedClientLifetime<T>.ClientLease NotifyObserver<T>(
        IObserver<T> observer,
        SharedClientLifetime<T>.ClientLease lease)
        where T : class, IDisposable
    {
        try
        {
            observer.OnNext(lease.Client);
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    /// <summary>Owns one shared client per active subscription wave.</summary>
    /// <typeparam name="T">The disposable client type.</typeparam>
    /// <param name="factory">Creates a client for a new subscription wave.</param>
    /// <param name="closeAsync">Ends the work of a client before its disposal.</param>
    internal sealed class SharedClientLifetime<T>(Func<T> factory, Func<T, Task> closeAsync)
        where T : class, IDisposable
    {
        /// <summary>Serializes acquisition and release.</summary>
#if NET9_0_OR_GREATER
        private readonly Lock _gate = new();
#else
        private readonly object _gate = new();
#endif

        /// <summary>Stores the active shared client.</summary>
        private T? _client;

        /// <summary>Tracks active leases.</summary>
        private int _leaseCount;

        /// <summary>Initializes a new instance of the <see cref="SharedClientLifetime{T}"/> class.</summary>
        /// <param name="factory">Creates a client for a new subscription wave.</param>
        internal SharedClientLifetime(Func<T> factory)
            : this(factory, static _ => Task.CompletedTask)
        {
        }

        /// <summary>Acquires a client lease.</summary>
        /// <returns>A lease over the current shared client.</returns>
        internal ClientLease Acquire()
        {
            lock (_gate)
            {
                _client ??= factory();
                _leaseCount++;
                return new(this, _client);
            }
        }

        /// <summary>Releases one lease, then closes and disposes the client after the final release.</summary>
        /// <returns>A task that completes when the client is disposed or still in use.</returns>
        private async Task ReleaseAsync()
        {
            T? client = null;
            lock (_gate)
            {
                _leaseCount--;
                if (_leaseCount == 0)
                {
                    client = _client;
                    _client = null;
                }
            }

            if (client is null)
            {
                return;
            }

            try
            {
                await closeAsync(client).ConfigureAwait(false);
            }
            finally
            {
                client.Dispose();
            }
        }

        /// <summary>Owns one subscription's share of the client lifetime.</summary>
        /// <param name="owner">The shared lifetime owner.</param>
        /// <param name="client">The leased client.</param>
        internal sealed class ClientLease(SharedClientLifetime<T> owner, T client) : IDisposable, IAsyncDisposable
        {
            /// <summary>The longest time that an asynchronous disposal waits for the client.</summary>
            /// <remarks>A client cannot finish while one of its message handlers waits for the disposal.</remarks>
            private static readonly TimeSpan CloseWait = TimeSpan.FromMilliseconds(250);

            /// <summary>Tracks whether this lease was released.</summary>
            private int _disposed;

            /// <summary>Gets the leased client.</summary>
            internal T Client { get; } = client;

            /// <inheritdoc/>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Dispose() => Release();

            /// <inheritdoc/>
            public async ValueTask DisposeAsync()
            {
                var released = ReleaseAsync();
                if (!released.IsCompleted)
                {
                    _ = await Task.WhenAny(released, Task.Delay(CloseWait)).ConfigureAwait(false);
                }
            }

            /// <summary>Releases the lease and closes an unused client in the background.</summary>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal void Release() => _ = ReleaseAsync();

            /// <summary>Releases the lease once.</summary>
            /// <returns>A task that completes when an unused client is disposed.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private Task ReleaseAsync() =>
                Interlocked.Exchange(ref _disposed, 1) == 0 ? owner.ReleaseAsync() : Task.CompletedTask;
        }
    }
}
