// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Creates MQTT server observable sequences.</summary>
public static class Create
{
    /// <summary>Defines the maximum number of attempts used when starting a server sequence.</summary>
    private const int MaximumServerRetries = 3;

    /// <summary>Defines the retained-message persistence file name.</summary>
    private const string RetainedMessagesFileName = "RetainedMessages.json";

    /// <summary>Gets the MQTT server factory.</summary>
    public static MqttServerFactory MqttFactory { get; private set; } = new();

    /// <summary>Sets the MQTT server factory.</summary>
    /// <param name="mqttFactory">The MQTT server factory.</param>
    public static void NewMqttFactory(MqttServerFactory mqttFactory)
    {
        ArgumentNullException.ThrowIfNull(mqttFactory);
        MqttFactory = mqttFactory;
    }

    /// <summary>Creates an MQTT server observable sequence.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <returns>An observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder) =>
        MqttServer(builder, new MqttServerLifetimeOptions());

    /// <summary>Creates an MQTT server observable sequence using a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <returns>An observable server sequence.</returns>
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return MqttServer(builder, new MqttServerLifetimeOptions { Logger = logger });
    }

    /// <summary>Creates an MQTT server observable sequence using explicit adapters.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <returns>An observable server sequence.</returns>
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters)
    {
        ArgumentNullException.ThrowIfNull(serverAdapters);

        return MqttServer(builder, new MqttServerLifetimeOptions { Adapters = serverAdapters });
    }

    /// <summary>Creates an MQTT server observable sequence using explicit adapters and a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <returns>An observable server sequence.</returns>
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters,
        IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(serverAdapters);
        ArgumentNullException.ThrowIfNull(logger);

        return MqttServer(
            builder,
            new MqttServerLifetimeOptions { Adapters = serverAdapters, Logger = logger });
    }

    /// <summary>Creates an MQTT server observable sequence with configured start and stop behavior.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="options">Configures the pre-start callback, the stop, the retained-message store, the logger and the adapters.</param>
    /// <returns>An observable server sequence.</returns>
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        MqttServerLifetimeOptions options)
    {
        var lifetime = CreateLifetime(builder, options);
        return SignalFactory.Create<(MqttServer Server, MqttServerSession Disposable)>(async (observer, cancellationToken) =>
        {
            var session = await lifetime.AcquireAsync(cancellationToken).ConfigureAwait(false);
            return await NotifySynchronousObserverAsync(observer, session).ConfigureAwait(false);
        }).Retry(MaximumServerRetries);
    }

    /// <summary>Creates an asynchronous MQTT server sequence.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder) =>
        MqttServerSignal(builder, new MqttServerLifetimeOptions());

    /// <summary>Creates an asynchronous MQTT server sequence using a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return MqttServerSignal(builder, new MqttServerLifetimeOptions { Logger = logger });
    }

    /// <summary>Creates an asynchronous MQTT server sequence using explicit adapters.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters)
    {
        ArgumentNullException.ThrowIfNull(serverAdapters);

        return MqttServerSignal(builder, new MqttServerLifetimeOptions { Adapters = serverAdapters });
    }

    /// <summary>Creates an asynchronous MQTT server sequence using explicit adapters and a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters,
        IMqttNetLogger logger)
    {
        ArgumentNullException.ThrowIfNull(serverAdapters);
        ArgumentNullException.ThrowIfNull(logger);

        return MqttServerSignal(
            builder,
            new MqttServerLifetimeOptions { Adapters = serverAdapters, Logger = logger });
    }

    /// <summary>Creates an asynchronous MQTT server sequence with configured start and stop behavior.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="options">Configures the pre-start callback, the stop, the retained-message store, the logger and the adapters.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        MqttServerLifetimeOptions options)
    {
        var lifetime = CreateLifetime(builder, options);
        return SignalAsync.Create<(MqttServer Server, MqttServerSession Disposable)>(
            async (observer, cancellationToken) =>
        {
            MqttServerSession session;
            try
            {
                session = await lifetime.AcquireAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Retry only repeats a source that completes with the failure.
                await observer.OnCompletedAsync(ReactiveUI.Primitives.Result.Failure(exception)).ConfigureAwait(false);
                return DisposableAsync.Empty;
            }

            return await NotifyObserverAsync(observer, session, cancellationToken).ConfigureAwait(false);
        }).Retry(MaximumServerRetries);
    }

    /// <summary>Creates an MQTT server observable sequence with retained messages.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <returns>An observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessages(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder) =>
        MqttServerWithRetainedMessages(builder, (string?)null);

    /// <summary>Creates an MQTT server observable sequence with retained messages.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="retainedMessageDirectory">The retained-message directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>An observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessages(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        string? retainedMessageDirectory) =>
        MqttServer(builder, new MqttServerLifetimeOptions { RetainedMessageStore = CreateFileStore(retainedMessageDirectory) });

    /// <summary>Creates an MQTT server observable sequence with retained messages using a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <returns>An observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessages(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IMqttNetLogger logger) =>
        MqttServerWithRetainedMessages(builder, logger, (string?)null);

    /// <summary>Creates an MQTT server observable sequence with retained messages using a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <param name="retainedMessageDirectory">The retained-message directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>An observable server sequence.</returns>
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessages(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IMqttNetLogger logger,
        string? retainedMessageDirectory)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return MqttServer(
            builder,
            new MqttServerLifetimeOptions { Logger = logger, RetainedMessageStore = CreateFileStore(retainedMessageDirectory) });
    }

    /// <summary>Creates an MQTT server observable sequence with retained messages using explicit adapters.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <returns>An observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessages(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters) =>
        MqttServerWithRetainedMessages(builder, serverAdapters, (string?)null);

    /// <summary>Creates an MQTT server observable sequence with retained messages using explicit adapters.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <param name="retainedMessageDirectory">The retained-message directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>An observable server sequence.</returns>
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessages(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters,
        string? retainedMessageDirectory)
    {
        ArgumentNullException.ThrowIfNull(serverAdapters);

        return MqttServer(
            builder,
            new MqttServerLifetimeOptions { Adapters = serverAdapters, RetainedMessageStore = CreateFileStore(retainedMessageDirectory) });
    }

    /// <summary>Creates an MQTT server observable sequence with retained messages using explicit adapters and a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <returns>An observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessages(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters,
        IMqttNetLogger logger) =>
        MqttServerWithRetainedMessages(builder, serverAdapters, logger, (string?)null);

    /// <summary>Creates an MQTT server observable sequence with retained messages using explicit adapters and a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <param name="retainedMessageDirectory">The retained-message directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>An observable server sequence.</returns>
    public static IObservable<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessages(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters,
        IMqttNetLogger logger,
        string? retainedMessageDirectory)
    {
        ArgumentNullException.ThrowIfNull(serverAdapters);
        ArgumentNullException.ThrowIfNull(logger);

        return MqttServer(
            builder,
            new MqttServerLifetimeOptions { Adapters = serverAdapters, Logger = logger, RetainedMessageStore = CreateFileStore(retainedMessageDirectory) });
    }

    /// <summary>Creates an asynchronous MQTT server sequence with retained messages.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessagesSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder) =>
        MqttServerWithRetainedMessagesSignal(builder, (string?)null);

    /// <summary>Creates an asynchronous MQTT server sequence with retained messages.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="retainedMessageDirectory">The retained-message directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessagesSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        string? retainedMessageDirectory) =>
        MqttServerSignal(builder, new MqttServerLifetimeOptions { RetainedMessageStore = CreateFileStore(retainedMessageDirectory) });

    /// <summary>Creates an asynchronous MQTT server sequence with retained messages using a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessagesSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IMqttNetLogger logger) =>
        MqttServerWithRetainedMessagesSignal(builder, logger, (string?)null);

    /// <summary>Creates an asynchronous MQTT server sequence with retained messages using a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <param name="retainedMessageDirectory">The retained-message directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessagesSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IMqttNetLogger logger,
        string? retainedMessageDirectory)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return MqttServerSignal(
            builder,
            new MqttServerLifetimeOptions { Logger = logger, RetainedMessageStore = CreateFileStore(retainedMessageDirectory) });
    }

    /// <summary>Creates an asynchronous MQTT server sequence with retained messages using explicit adapters.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessagesSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters) =>
        MqttServerWithRetainedMessagesSignal(builder, serverAdapters, (string?)null);

    /// <summary>Creates an asynchronous MQTT server sequence with retained messages using explicit adapters.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <param name="retainedMessageDirectory">The retained-message directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessagesSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters,
        string? retainedMessageDirectory)
    {
        ArgumentNullException.ThrowIfNull(serverAdapters);

        return MqttServerSignal(
            builder,
            new MqttServerLifetimeOptions { Adapters = serverAdapters, RetainedMessageStore = CreateFileStore(retainedMessageDirectory) });
    }

    /// <summary>Creates an asynchronous MQTT server sequence with retained messages using explicit adapters and a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessagesSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters,
        IMqttNetLogger logger) =>
        MqttServerWithRetainedMessagesSignal(builder, serverAdapters, logger, (string?)null);

    /// <summary>Creates an asynchronous MQTT server sequence with retained messages using explicit adapters and a logger.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="serverAdapters">The server adapters used by the created server.</param>
    /// <param name="logger">The MQTTnet logger used by the created server.</param>
    /// <param name="retainedMessageDirectory">The retained-message directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>An asynchronous observable server sequence.</returns>
    public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)>
        MqttServerWithRetainedMessagesSignal(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        IEnumerable<IMqttServerAdapter> serverAdapters,
        IMqttNetLogger logger,
        string? retainedMessageDirectory)
    {
        ArgumentNullException.ThrowIfNull(serverAdapters);
        ArgumentNullException.ThrowIfNull(logger);

        return MqttServerSignal(
            builder,
            new MqttServerLifetimeOptions { Adapters = serverAdapters, Logger = logger, RetainedMessageStore = CreateFileStore(retainedMessageDirectory) });
    }

    /// <summary>Notifies an asynchronous observer and releases the session if the observer rejects it.</summary>
    /// <param name="observer">The observer receiving the server session.</param>
    /// <param name="session">The acquired server session.</param>
    /// <param name="cancellationToken">Cancels the observer notification.</param>
    /// <returns>The accepted server session.</returns>
    internal static async ValueTask<MqttServerSession> NotifyObserverAsync(
        IObserverAsync<(MqttServer Server, MqttServerSession Disposable)> observer,
        MqttServerSession session,
        CancellationToken cancellationToken)
    {
        try
        {
            await observer.OnNextAsync((session.Server, session), cancellationToken).ConfigureAwait(false);
            return session;
        }
        catch (Exception exception)
        {
            await session.DisposeAsync().ConfigureAwait(false);
            return await ValueTask.FromException<MqttServerSession>(exception).ConfigureAwait(false);
        }
    }

    /// <summary>Notifies a synchronous observer and releases the session if the observer rejects it.</summary>
    /// <param name="observer">The observer receiving the server session.</param>
    /// <param name="session">The acquired server session.</param>
    /// <returns>The accepted server session.</returns>
    internal static async ValueTask<MqttServerSession> NotifySynchronousObserverAsync(
        IObserver<(MqttServer Server, MqttServerSession Disposable)> observer,
        MqttServerSession session)
    {
        try
        {
            observer.OnNext((session.Server, session));
            return session;
        }
        catch (Exception exception)
        {
            await session.DisposeAsync().ConfigureAwait(false);
            return await ValueTask.FromException<MqttServerSession>(exception).ConfigureAwait(false);
        }
    }

    /// <summary>Creates the lifetime of a shared server that the host network can open.</summary>
    /// <param name="builder">Configures the server options.</param>
    /// <param name="options">Configures the start and the stop.</param>
    /// <returns>The lifetime.</returns>
    private static MqttServerLifetime CreateLifetime(
        Func<MqttServerOptionsBuilder, MqttServerOptions> builder,
        MqttServerLifetimeOptions options)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(options);

        var factory = MqttFactory;
        var serverOptions = builder(factory.CreateServerOptionsBuilder()).AdaptToHost(ListenerProbe.CanBind(IPAddress.IPv6Any));
        return new(factory, serverOptions, options);
    }

    /// <summary>Creates the default file store of a directory.</summary>
    /// <param name="retainedMessageDirectory">The directory, or <see langword="null"/> for the system temporary directory.</param>
    /// <returns>The file store.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static FileMqttRetainedMessageStore CreateFileStore(string? retainedMessageDirectory) =>
        new(Path.Combine(retainedMessageDirectory ?? Path.GetTempPath(), RetainedMessagesFileName));
}
