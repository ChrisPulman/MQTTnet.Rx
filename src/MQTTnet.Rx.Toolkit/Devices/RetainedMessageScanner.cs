// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Diagnostics;

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>
/// Reads the retained messages of a broker with a connection of its own. It ends when no further message arrives, or at a limit that
/// protects the broker and the memory of this computer.
/// </summary>
/// <param name="report">Receives each message on a thread pool thread.</param>
/// <param name="limit">The number of messages after which the scan ends.</param>
/// <param name="timeProvider">The clock.</param>
internal sealed class RetainedMessageScanner(Action<MqttApplicationMessage> report, int limit, TimeProvider timeProvider)
{
    /// <summary>The usual limit of a scan.</summary>
    internal const int MaximumMessages = 50_000;

    /// <summary>The time without a further message after which the scan ends.</summary>
    internal static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(2);

    /// <summary>The first reason code of a refusal.</summary>
    private const int FirstRefusal = 0x80;

    /// <summary>Completes with null at the end of the messages, or with the reason of a lost connection.</summary>
    private readonly TaskCompletionSource<string?> _end = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Counts the messages.</summary>
    private int _count;

    /// <summary>Runs the scan once.</summary>
    /// <param name="options">The options of the connection.</param>
    /// <param name="topicFilter">The topic filter.</param>
    /// <param name="cancellationToken">Cancels the scan.</param>
    /// <returns>The number of messages.</returns>
    /// <exception cref="InvalidOperationException">The broker refused the connection or the topic filter, or the connection was lost.</exception>
    /// <exception cref="OperationCanceledException">The scan was cancelled.</exception>
    internal async Task<int> RunAsync(MqttClientOptions options, string topicFilter, CancellationToken cancellationToken)
    {
        await using var temporary = new TemporaryClient(options);
        var client = temporary.Client;
        await using var timer = timeProvider.CreateTimer(_ => _end.TrySetResult(null), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        var connect = await client.ConnectAsync(options, cancellationToken).ConfigureAwait(false);
        if (connect.ResultCode != MqttClientConnectResultCode.Success)
        {
            throw new InvalidOperationException(
                $"The broker refused the connection: {MqttReasonDescriber.Describe(connect.ResultCode, connect.ReasonString, connect.UserProperties)}.");
        }

        client.DisconnectedAsync += args =>
        {
            _ = _end.TrySetResult($"The connection was lost: {args.Reason}.");
            return Task.CompletedTask;
        };
        client.ApplicationMessageReceivedAsync += args =>
        {
            Receive(args.ApplicationMessage, timer);
            return Task.CompletedTask;
        };
        var subscribe = await client.SubscribeAsync(topicFilter, MqttQualityOfServiceLevel.AtLeastOnce, cancellationToken).ConfigureAwait(false);
        foreach (var item in subscribe.Items)
        {
            if ((int)item.ResultCode >= FirstRefusal)
            {
                throw new InvalidOperationException(
                    $"The broker refused '{topicFilter}': {MqttReasonDescriber.Describe(item.ResultCode, subscribe.ReasonString, subscribe.UserProperties)}.");
            }
        }

        _ = timer.Change(QuietPeriod, Timeout.InfiniteTimeSpan);
        var failure = await _end.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        return failure is null ? Volatile.Read(ref _count) : throw new InvalidOperationException(failure);
    }

    /// <summary>Reports a retained message and extends the scan. Other messages do not extend it.</summary>
    /// <param name="message">The message.</param>
    /// <param name="timer">Ends the scan.</param>
    internal void Receive(MqttApplicationMessage message, ITimer timer)
    {
        if (!message.Retain || Volatile.Read(ref _count) >= limit)
        {
            return;
        }

        report(message);
        if (Interlocked.Increment(ref _count) == limit)
        {
            _ = _end.TrySetResult(null);
            return;
        }

        _ = timer.Change(QuietPeriod, Timeout.InfiniteTimeSpan);
    }
}
