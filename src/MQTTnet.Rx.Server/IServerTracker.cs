// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Follows one broker from its creation to its disposal.</summary>
/// <typeparam name="T">The value type.</typeparam>
internal interface IServerTracker<T> : IDisposable
{
    /// <summary>Waits for the next value.</summary>
    /// <param name="cancellationToken">Cancels waiting.</param>
    /// <returns>The value.</returns>
    ValueTask<T> ReadAsync(CancellationToken cancellationToken);
}
