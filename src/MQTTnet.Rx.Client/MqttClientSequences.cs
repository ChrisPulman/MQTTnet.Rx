// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Combines client sequences with operators that follow a client across its connections.</summary>
internal static class MqttClientSequences
{
    /// <summary>Follows the most recent client. A client that is emitted again after a reconnect is not restarted.</summary>
    /// <typeparam name="TClient">The client type.</typeparam>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="clients">The client sequence.</param>
    /// <param name="selector">Observes one client.</param>
    /// <returns>The results of the most recent client.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<TResult> FollowClient<TClient, TResult>(
        IObservable<TClient> clients,
        Func<TClient, IObservable<TResult>> selector)
        where TClient : class =>
        clients.DistinctUntilChanged().Select(selector).Switch();
}
