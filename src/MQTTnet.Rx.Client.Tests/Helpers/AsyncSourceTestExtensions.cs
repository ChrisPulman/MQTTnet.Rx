// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Async;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Creates asynchronous sequences with the bridge of the client library.</summary>
internal static class AsyncSourceTestExtensions
{
    /// <summary>Provides the bridge for a synchronous sequence.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="source">The synchronous sequence.</param>
    extension<T>(IObservable<T> source)
    {
        /// <summary>Converts the sequence without a conflict with the bridge of ReactiveUI.Primitives.</summary>
        /// <returns>The asynchronous sequence.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservableAsync<T> ToAsyncSource() => ObservableBridgeCompatibilityExtensions.ToSignal(source);
    }
}
