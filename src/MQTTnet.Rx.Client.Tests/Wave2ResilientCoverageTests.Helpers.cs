// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using ReactiveUI.Primitives.Async;

#if REACTIVE_SHIM
using ClientImplementation = MQTTnet.Rx.Client.Reactive.ResilientClient.Internal.ResilientMqttClient;
using ClientInternals = MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
using ClientImplementation = MQTTnet.Rx.Client.ResilientClient.Internal.ResilientMqttClient;
using ClientInternals = MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Provides deterministic test infrastructure for resilient-client coverage.</summary>
public partial class Wave2ResilientCoverageTests
{
    /// <summary>Creates the internal resilient client around a scripted MQTT client.</summary>
    /// <param name="internalClient">The underlying MQTT client.</param>
    /// <returns>The resilient client instance.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static ClientImplementation CreateClient(IMqttClient internalClient)
    {
        var factory = new MqttClientFactory();
        return new(internalClient, factory.DefaultLogger);
    }

    /// <summary>Creates deterministic resilient-client options.</summary>
    /// <param name="storage">The optional storage implementation.</param>
    /// <param name="maxPendingMessages">The maximum pending-message count.</param>
    /// <param name="overflowStrategy">The pending-message overflow strategy.</param>
    /// <param name="maxTopicFilters">The maximum subscription batch size.</param>
    /// <returns>The configured options.</returns>
    private static ResilientMqttClientOptions CreateOptions(
        IResilientMqttClientStorage? storage = null,
        int maxPendingMessages = int.MaxValue,
        MqttPendingMessagesOverflowStrategy overflowStrategy = MqttPendingMessagesOverflowStrategy.DropNewMessage,
        int maxTopicFilters = int.MaxValue) =>
        new()
        {
            ClientOptions = new MqttClientOptionsBuilder().WithTcpServer(BrokerHost).Build(),
            AutoReconnectDelay = TimeSpan.Zero,
            ConnectionCheckInterval = TimeSpan.FromMilliseconds(PollingIntervalMilliseconds),
            Storage = storage,
            MaxPendingMessages = maxPendingMessages,
            PendingMessagesOverflowStrategy = overflowStrategy,
            MaxTopicFiltersInSubscribeUnsubscribePackets = maxTopicFilters,
        };

    /// <summary>Creates a resilient application message.</summary>
    /// <param name="topic">The MQTT topic.</param>
    /// <returns>The managed application message.</returns>
    private static ResilientMqttApplicationMessage CreateManagedMessage(string topic) =>
        new() { Id = Guid.NewGuid(), ApplicationMessage = new() { Topic = topic, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtMostOnce, }, };

    /// <summary>Gets an internal type from the client assembly.</summary>
    /// <param name="typeName">The fully qualified type name.</param>
    /// <returns>The resolved type.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>typeof(Create).Assembly.GetType(typeName, throwOnError: true)</c> is <see langword="null"/>.</exception>
    private static Type GetClientAssemblyType(string typeName) =>
        typeName switch
        {
            ResilientClientTypeName => typeof(ClientImplementation),
            StorageManagerTypeName => typeof(ClientInternals.ResilientMqttClientStorageManager),
            ResilientMessageBuilderTypeName => typeof(ClientInternals.ResilientMqttApplicationMessageBuilder),
            SendSubscriptionResultsTypeName => typeof(ClientInternals.SendSubscriptionResults),
            _ => throw new InvalidOperationException($"The {typeName} type could not be resolved."),
        };

    /// <summary>Creates an internal object through its typed constructor.</summary>
    /// <param name="type">The object type.</param>
    /// <param name="arguments">The constructor arguments.</param>
    /// <returns>The created object.</returns>
    /// <exception cref="TargetInvocationException">A constructor rejected its arguments.</exception>
    private static object CreateInternal(Type type, params object?[] arguments)
    {
        try
        {
            return type.Name switch
            {
                "ResilientMqttApplicationMessageBuilder" => new ClientInternals.ResilientMqttApplicationMessageBuilder(),
                "ResilientMqttClientStorageManager" => new ClientInternals.ResilientMqttClientStorageManager((IResilientMqttClientStorage)arguments[0]!),
                "SendSubscriptionResults" => new ClientInternals.SendSubscriptionResults(
                    (List<MqttClientSubscribeResult>)arguments[0]!,
                    (List<MqttClientUnsubscribeResult>)arguments[1]!),
                _ => new ClientImplementation((IMqttClient)arguments[0]!, (MQTTnet.Diagnostics.Logger.IMqttNetLogger)arguments[1]!),
            };
        }
        catch (ArgumentException exception)
        {
            throw new TargetInvocationException(exception);
        }
    }

    /// <summary>Invokes an instance method with exact parameter types.</summary>
    /// <param name="instance">The target instance.</param>
    /// <param name="methodName">The method name.</param>
    /// <param name="parameterTypes">The exact parameter types.</param>
    /// <param name="arguments">The invocation arguments.</param>
    /// <returns>The invocation result.</returns>
    /// <exception cref="TargetInvocationException">The builder operation failed.</exception>
    private static object? InvokeInstance(object instance, string methodName, Type[] parameterTypes, object?[] arguments)
    {
        var builder = (ClientInternals.ResilientMqttApplicationMessageBuilder)instance;
        try
        {
            return methodName switch
            {
                "WithId" => builder.WithId((Guid)arguments[0]!),
                "Build" => builder.Build(),
                _ when parameterTypes[0] == typeof(MqttApplicationMessage) => builder.WithApplicationMessage((MqttApplicationMessage)arguments[0]!),
                _ => builder.WithApplicationMessage((Action<MqttApplicationMessageBuilder>)arguments[0]!),
            };
        }
        catch (ArgumentException exception)
        {
            throw new TargetInvocationException(exception);
        }
        catch (InvalidOperationException exception)
        {
            throw new TargetInvocationException(exception);
        }
    }

    /// <summary>Invokes a static method with exact parameter types.</summary>
    /// <param name="methodName">The method name.</param>
    /// <param name="arguments">The invocation arguments.</param>
    /// <returns>The invocation result.</returns>
    /// <exception cref="TargetInvocationException">The builder operation failed.</exception>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static TimeSpan InvokeStatic(string methodName, object?[] arguments) =>
        ClientImplementation.GetRemainingTime(
            GetInvocationResult<TimeSpan>(arguments[0], methodName),
            GetInvocationResult<TimeSpan>(arguments[1], methodName));

    /// <summary>Invokes a private task-returning method.</summary>
    /// <param name="instance">The target instance.</param>
    /// <param name="methodName">The method name.</param>
    /// <param name="arguments">The invocation arguments.</param>
    /// <returns>The method task.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>method.Invoke(instance, arguments) as Task</c> is <see langword="null"/>.</exception>
    private static Task InvokeTaskCoreAsync(object instance, string methodName, params object?[] arguments) =>
        instance is ClientImplementation implementation ? methodName switch
        {
            "TryPublishQueuedMessageAsync" => implementation.TryPublishQueuedMessageAsync(
                GetInvocationResult<ResilientMqttApplicationMessage>(arguments[0], methodName),
                GetInvocationResult<CancellationToken>(arguments[1], methodName)),
            "PublishReconnectSubscriptionsAsync" => implementation.PublishReconnectSubscriptionsAsync(GetInvocationResult<CancellationToken>(arguments[0], methodName)),
            "TryMaintainConnectionAsync" => implementation.TryMaintainConnectionAsync(GetInvocationResult<CancellationToken>(arguments[0], methodName)),
            "PublishQueuedMessagesAsync" => implementation.PublishQueuedMessagesAsync(GetInvocationResult<CancellationToken>(arguments[0], methodName)),
            _ => implementation.HandleSubscriptionExceptionAsync(GetInvocationResult<Exception>(arguments[0], methodName), (List<MqttTopicFilter>?)arguments[1], (List<string>?)arguments[2]),
        } : ((ClientInternals.ResilientMqttClientStorageManager)instance)
            .RemoveAsync(GetInvocationResult<ResilientMqttApplicationMessage>(arguments[0], methodName));

    /// <summary>Invokes and awaits a private task-returning method.</summary>
    /// <param name="instance">The target instance.</param>
    /// <param name="methodName">The method name.</param>
    /// <param name="arguments">The invocation arguments.</param>
    /// <returns>A task representing the method invocation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task InvokeTaskAsync(object instance, string methodName, params object?[] arguments) =>
        InvokeTaskCoreAsync(instance, methodName, arguments);

    /// <summary>Assigns the private options property.</summary>
    /// <param name="client">The resilient client.</param>
    /// <param name="options">The options value.</param>
    private static void SetOptions(IResilientMqttClient client, ResilientMqttClientOptions? options) =>
        ((ClientImplementation)client).Options = options;

    /// <summary>Creates and assigns a storage manager to the resilient client.</summary>
    /// <param name="client">The resilient client.</param>
    /// <param name="storage">The storage implementation.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void SetStorageManager(IResilientMqttClient client, IResilientMqttClientStorage storage) =>
        ((ClientImplementation)client).SetStorage(storage);

    /// <summary>Gets the private reconnect-subscription dictionary.</summary>
    /// <param name="client">The resilient client.</param>
    /// <returns>The reconnect-subscription dictionary.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Dictionary<string, MqttTopicFilter> GetReconnectSubscriptions(IResilientMqttClient client) =>
        ((ClientImplementation)client).ReconnectSubscriptions;

    /// <summary>Creates a null reference for argument-validation tests.</summary>
    /// <typeparam name="T">The reference type to represent as null.</typeparam>
    /// <returns>A null reference represented as the requested type.</returns>
    private static T CreateNullArgument<T>()
        where T : class
    {
        object? nullArgument = null;
        return System.Runtime.CompilerServices.Unsafe.As<object?, T>(ref nullArgument);
    }

    /// <summary>Converts a reflection result to its expected non-null type.</summary>
    /// <typeparam name="T">The expected result type.</typeparam>
    /// <param name="result">The reflection result.</param>
    /// <param name="operationName">The operation that produced the result.</param>
    /// <returns>The typed reflection result.</returns>
    /// <exception cref="InvalidOperationException">The result does not have the expected type.</exception>
    private static T GetInvocationResult<T>(object? result, string operationName) =>
        result is T typedResult
            ? typedResult
            : throw new InvalidOperationException($"The {operationName} operation returned an unexpected result.");

    /// <summary>Subscribes to and explicitly disposes an asynchronous observable.</summary>
    /// <typeparam name="T">The observable value type.</typeparam>
    /// <param name="observable">The observable to exercise.</param>
    /// <returns>A task representing subscription disposal.</returns>
    private static async Task SubscribeThenDisposeAsync<T>(IObservableAsync<T> observable)
    {
        var subscription = await observable.SubscribeAsync(
            static (_, _) => ValueTask.CompletedTask,
            CancellationToken.None);
        await subscription.DisposeAsync();
    }

    /// <summary>Waits for a deterministic condition to become true.</summary>
    /// <param name="condition">The completion condition.</param>
    /// <returns>A task representing the wait.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(PollingTimeoutSeconds));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(PollingIntervalMilliseconds));
        while (!condition())
        {
            _ = await timer.WaitForNextTickAsync(cancellation.Token);
        }
    }

    /// <summary>Records messages saved by resilient-client persistence.</summary>
    private sealed class Wave2ResilientStorage : IResilientMqttClientStorage
    {
        /// <summary>Gets the number of save calls.</summary>
        internal int SaveCount { get; private set; }

        /// <summary>Gets the most recently saved messages.</summary>
        internal List<ResilientMqttApplicationMessage> LastSavedMessages { get; private set; } = [];

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Task<IList<ResilientMqttApplicationMessage>> LoadQueuedMessagesAsync() =>
            Task.FromResult<IList<ResilientMqttApplicationMessage>>([]);

        /// <inheritdoc/>
        public Task SaveQueuedMessagesAsync(IList<ResilientMqttApplicationMessage> messages)
        {
            SaveCount++;
            LastSavedMessages = [.. messages];
            return Task.CompletedTask;
        }
    }
}
