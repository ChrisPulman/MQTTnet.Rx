// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>Limits the time that a broker exchange can take.</summary>
internal static class OperationDeadline
{
    /// <summary>Runs an exchange and reports an explicit timeout when the broker does not answer in time.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="operation">The operation name used in the timeout message.</param>
    /// <param name="limit">The longest accepted duration.</param>
    /// <param name="timeProvider">The clock that measures the limit.</param>
    /// <param name="exchange">The exchange to run.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The result of the exchange.</returns>
    /// <exception cref="TimeoutException">The exchange did not finish within <paramref name="limit"/>.</exception>
    internal static async Task<T> RunAsync<T>(
        string operation,
        TimeSpan limit,
        TimeProvider timeProvider,
        Func<CancellationToken, Task<T>> exchange,
        CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(limit, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        try
        {
            return await exchange(linked.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            var seconds = limit.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
            throw new TimeoutException($"{operation} timed out after {seconds} s without an answer from the broker.", exception);
        }
    }
}
