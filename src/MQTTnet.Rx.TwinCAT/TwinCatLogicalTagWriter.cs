// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive.Signals;
using ObserverFactory = System.Reactive.Observer;
#else
using ReactiveUI.Primitives.Signals;
using ObserverFactory = ReactiveUI.Primitives.Advanced.Witness;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Writes MQTT payloads to TwinCAT logical tags one after the other.</summary>
internal static class TwinCatLogicalTagWriter
{
    /// <summary>The time a PLC has to confirm one write when the caller sets no other limit.</summary>
    internal static readonly TimeSpan DefaultWriteTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Holds one gate for each logical-tag client.</summary>
    /// <remarks>
    /// The client writes a structure member by reading the whole structure, changing the member and writing the structure back.
    /// Two such writes must not overlap, even when they come from different bridges.
    /// </remarks>
    private static readonly ConditionalWeakTable<TwinCatLogicalTagClient, SemaphoreSlim> WriteGates = [];

    /// <summary>Writes the values of every message in the order in which the messages arrive.</summary>
    /// <param name="messages">The received messages.</param>
    /// <param name="tags">The configured logical-tag client.</param>
    /// <param name="payloadFactory">Converts one payload to logical-tag values.</param>
    /// <param name="onError">Receives failures, or <see langword="null"/> to write them to the trace listeners.</param>
    /// <param name="writeTimeout">The time the PLC has to confirm the values of one message.</param>
    /// <param name="timeProvider">Measures the timeout.</param>
    /// <returns>A disposable that ends the bridge and cancels the active write.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The timeout is neither positive nor infinite.</exception>
    internal static IDisposable Subscribe(
        IObservable<MqttApplicationMessageReceivedEventArgs> messages,
        TwinCatLogicalTagClient tags,
        Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory,
        Action<Exception>? onError,
        TimeSpan writeTimeout,
        TimeProvider timeProvider)
    {
        if (writeTimeout <= TimeSpan.Zero && writeTimeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(writeTimeout), writeTimeout, "The write timeout must be positive or infinite.");
        }

        return messages
            .Select(message =>
            {
                var payload = message.ApplicationMessage.ConvertPayloadToString();
                return Signal.FromAsync(async cancellationToken =>
                {
                    try
                    {
                        await WriteWithTimeoutAsync(tags, payloadFactory(payload), writeTimeout, timeProvider, cancellationToken)
                            .ConfigureAwait(false);
                    }
                    catch (Exception error) when (!cancellationToken.IsCancellationRequested)
                    {
                        TwinCatBridgeDiagnostics.Report(onError, TwinCatBridgeDiagnostics.WriteFailure, error);
                    }

                    return true;
                });
            })
            .Concat()
            .Subscribe(ObserverFactory.Create<bool>(
                static _ => { },
                error => TwinCatBridgeDiagnostics.Report(onError, TwinCatBridgeDiagnostics.SourceFailure, error)));
    }

    /// <summary>Writes logical tags and raises an error that names every rejected tag.</summary>
    /// <param name="tags">The configured logical-tag client.</param>
    /// <param name="values">The logical-tag values to write.</param>
    /// <param name="cancellationToken">A token that cancels the write operation.</param>
    /// <returns>The logical-tag write results.</returns>
    /// <exception cref="InvalidOperationException">The PLC rejected at least one value.</exception>
    internal static async Task<IReadOnlyList<TagOperationResult<LogicalTagValue>>> WriteLogicalTagsAsync(
        TwinCatLogicalTagClient tags,
        IReadOnlyCollection<LogicalTagValue> values,
        CancellationToken cancellationToken)
    {
        var results = await tags.WriteManyAsync(values, cancellationToken).ConfigureAwait(false);
        List<string>? failures = null;
        var index = 0;
        foreach (var value in values)
        {
            var result = results[index];
            index++;
            if (result.Succeeded)
            {
                continue;
            }

            failures ??= [];
            failures.Add($"Logical tag '{value.TagName}' was not written: {result.Error}");
        }

        return failures is null ? results : throw new InvalidOperationException(string.Join(' ', failures));
    }

    /// <summary>Waits for earlier writes of the client and writes the values within the time limit.</summary>
    /// <param name="tags">The configured logical-tag client.</param>
    /// <param name="values">The logical-tag values to write.</param>
    /// <param name="writeTimeout">The time the PLC has to confirm the values.</param>
    /// <param name="timeProvider">Measures the timeout.</param>
    /// <param name="cancellationToken">Cancels the wait and the write.</param>
    /// <returns>A task that completes when the PLC confirmed every value.</returns>
    /// <exception cref="TimeoutException">The PLC did not confirm the values in time.</exception>
    private static async Task WriteWithTimeoutAsync(
        TwinCatLogicalTagClient tags,
        IReadOnlyCollection<LogicalTagValue> values,
        TimeSpan writeTimeout,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var gate = WriteGates.GetValue(tags, static _ => new(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var limit = new CancellationTokenSource(writeTimeout, timeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
            try
            {
                _ = await WriteLogicalTagsAsync(tags, values, linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException error) when (limit.IsCancellationRequested)
            {
                throw new TimeoutException($"TwinCAT did not confirm the logical tag write within {writeTimeout}.", error);
            }
        }
        finally
        {
            _ = gate.Release();
        }
    }
}
