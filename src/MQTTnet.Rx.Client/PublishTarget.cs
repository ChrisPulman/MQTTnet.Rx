// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Describes how a kind of client publishes a message.</summary>
/// <typeparam name="TClient">The client type.</typeparam>
/// <typeparam name="TResult">The result type.</typeparam>
/// <param name="PublishAsync">Publishes a message and returns its result, or <see langword="null"/> to emit nothing.</param>
/// <param name="GetLimit">Gets the number of messages that a client accepts at the same time.</param>
/// <param name="IsReady">Determines whether a client can publish.</param>
/// <param name="CreateFailure">Creates the result of a message that cannot be published.</param>
/// <param name="ObserveResults">Observes results that a client reports later, or <see langword="null"/> when it reports
/// none.</param>
internal sealed record PublishTarget<TClient, TResult>(
    Func<TClient, MqttApplicationMessage, CancellationToken, Task<TResult?>> PublishAsync,
    Func<TClient, int> GetLimit,
    Func<TClient, bool> IsReady,
    Func<MqttApplicationMessage?, Exception, TResult?> CreateFailure,
    Func<TClient, IObservable<TResult>>? ObserveResults)
    where TClient : class
    where TResult : class;
