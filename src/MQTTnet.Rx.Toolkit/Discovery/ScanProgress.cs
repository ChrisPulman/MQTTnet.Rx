// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace MQTTnet.Rx.Toolkit.Discovery;

/// <summary>Counts the results of a scan.</summary>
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
        $"Checked {_finished} of {total} ports. Brokers: {_brokers}. Other open ports: {_others}.");

    /// <summary>Counts a result.</summary>
    /// <param name="result">The result.</param>
    internal void Add(ProbeResult result)
    {
        _finished++;
        if (result.Broker is not null)
        {
            _brokers++;
        }
        else if (result.IsOpen)
        {
            _others++;
        }
    }
}
