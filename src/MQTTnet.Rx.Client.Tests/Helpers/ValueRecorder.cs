// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Records values from any thread and lets a test wait until enough values have arrived.</summary>
/// <typeparam name="T">The recorded value type.</typeparam>
[System.Diagnostics.DebuggerDisplay("ValueRecorder: {_values.Count} values")]
public sealed class ValueRecorder<T>
{
    /// <summary>Protects the recorded values.</summary>
    private readonly Lock _gate = new();

    /// <summary>The recorded values in arrival order.</summary>
    private readonly List<T> _values = [];

    /// <summary>Completes and is replaced whenever a value arrives.</summary>
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets a copy of the recorded values.</summary>
    public IReadOnlyList<T> Values
    {
        get
        {
            lock (_gate)
            {
                return [.. _values];
            }
        }
    }

    /// <summary>Records one value.</summary>
    /// <param name="value">The value to record.</param>
    public void Add(T value)
    {
        TaskCompletionSource changed;
        lock (_gate)
        {
            _values.Add(value);
            changed = _changed;
            _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        changed.SetResult();
    }

    /// <summary>Waits until at least the requested number of values has been recorded.</summary>
    /// <param name="count">The number of values to wait for.</param>
    /// <param name="timeout">The longest time to wait.</param>
    /// <returns>A copy of the values recorded when the wait ended.</returns>
    public async Task<IReadOnlyList<T>> WaitForCountAsync(int count, TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        while (true)
        {
            Task changed;
            lock (_gate)
            {
                if (_values.Count >= count)
                {
                    return [.. _values];
                }

                changed = _changed.Task;
            }

            await changed.WaitAsync(cancellation.Token).ConfigureAwait(false);
        }
    }
}
