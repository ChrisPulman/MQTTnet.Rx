// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Follows the events of one broker from its creation to its disposal.</summary>
/// <typeparam name="T">The snapshot type.</typeparam>
internal interface IServerTracker<out T> : IDisposable
{
    /// <summary>Reads the current snapshot and then one snapshot after every change.</summary>
    /// <param name="cancellationToken">Ends the sequence.</param>
    /// <returns>The snapshots.</returns>
    IAsyncEnumerable<T> ReadAsync(CancellationToken cancellationToken);
}
