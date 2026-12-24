// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Records the requests of a client that several threads can use at the same time.</summary>
/// <typeparam name="T">The type of the requests.</typeparam>
internal sealed class RequestLog<T>
{
    /// <summary>Guards the requests.</summary>
    private readonly Lock _gate = new();

    /// <summary>Stores the requests in the order of their arrival.</summary>
    private readonly List<T> _requests = [];

    /// <summary>Adds requests.</summary>
    /// <param name="requests">The requests.</param>
    internal void Add(params ReadOnlySpan<T> requests)
    {
        lock (_gate)
        {
            _requests.AddRange(requests);
        }
    }

    /// <summary>Copies the requests that arrived until now.</summary>
    /// <returns>The copy.</returns>
    internal List<T> Copy()
    {
        lock (_gate)
        {
            return [.. _requests];
        }
    }
}
