// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Counts the results of a scan. Its members can be used from any thread.</summary>
/// <param name="total">The number of checks.</param>
internal sealed class ScanProgress(int total)
{
    /// <summary>Counts the brokers.</summary>
    private int _brokers;

    /// <summary>Counts the finished checks.</summary>
    private int _finished;

    /// <summary>Counts the open ports without a broker.</summary>
    private int _others;

    /// <inheritdoc/>
    public override string ToString() => string.Create(
        CultureInfo.CurrentCulture,
        $"Checked {Volatile.Read(ref _finished)} of {total} ports. Brokers: {Volatile.Read(ref _brokers)}. Other open ports: {Volatile.Read(ref _others)}.");

    /// <summary>Counts a result.</summary>
    /// <param name="result">The result.</param>
    internal void Add(ProbeResult result)
    {
        if (result.Broker is not null)
        {
            _ = Interlocked.Increment(ref _brokers);
        }
        else if (result.IsOpen)
        {
            _ = Interlocked.Increment(ref _others);
        }

        _ = Interlocked.Increment(ref _finished);
    }
}
