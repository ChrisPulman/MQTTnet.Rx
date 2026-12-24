// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.MessageHistory;

/// <summary>Publishes captured messages with the pauses of the original traffic.</summary>
/// <param name="session">The connected session.</param>
/// <param name="timeProvider">The clock.</param>
internal sealed class CaptureReplayer(IToolkitSession session, TimeProvider timeProvider)
{
    /// <summary>The number of failures in a row that end a replay.</summary>
    internal const int MaximumFailures = 10;

    /// <summary>Publishes the messages one after another. A late message is published at once.</summary>
    /// <param name="messages">The messages in the order of their time.</param>
    /// <param name="options">The replay options.</param>
    /// <param name="report">Receives the progress on the publishing thread.</param>
    /// <param name="cancellationToken">Stops the replay.</param>
    /// <returns>The final state.</returns>
    /// <exception cref="InvalidOperationException">Too many messages failed in a row.</exception>
    /// <exception cref="OperationCanceledException">The replay was stopped.</exception>
    internal async Task<ReplayProgress> RunAsync(
        IReadOnlyList<StoredMessage> messages,
        ReplayOptions options,
        Action<ReplayProgress> report,
        CancellationToken cancellationToken)
    {
        var progress = ReplayProgress.None with { Total = messages.Count };
        var start = timeProvider.GetTimestamp();
        var failuresInRow = 0;
        foreach (var message in messages)
        {
            var due = (message.Message.Timestamp - messages[0].Message.Timestamp) / options.Speed;
            var pause = due - timeProvider.GetElapsedTime(start);
            progress = progress with { Pause = pause > TimeSpan.Zero ? pause : TimeSpan.Zero };
            report(progress);
            if (pause > TimeSpan.Zero)
            {
                await Task.Delay(pause, timeProvider, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                _ = await session.PublishWithoutLogAsync(CapturedMessageConverter.Convert(message.Message, options), cancellationToken).ConfigureAwait(false);
                failuresInRow = 0;
                progress = progress with { Sent = progress.Sent + 1 };
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                failuresInRow++;
                progress = progress with { Failed = progress.Failed + 1, Problem = exception.Message };
                if (failuresInRow == MaximumFailures)
                {
                    throw new InvalidOperationException($"{MaximumFailures} messages in a row could not be published. {exception.Message}", exception);
                }
            }
        }

        return progress with { Pause = TimeSpan.Zero };
    }
}
