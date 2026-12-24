// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Formatter;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Statistics;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Publishes a capture to the connected broker.</summary>
/// <param name="context">The shared Toolkit services.</param>
internal sealed partial class ReplayViewModel(ToolkitContext context) : ViewModelBase, IDisposable
{
    /// <summary>Publishes the messages.</summary>
    private readonly CaptureReplayer _replayer = new(context.Session, context.TimeProvider);

    /// <summary>Stops the current replay, or is null.</summary>
    private CancellationTokenSource? _cancellation;

    /// <summary>Stores the latest progress, which the publishing thread writes.</summary>
    private ReplayProgress _progress = ReplayProgress.None;

    /// <summary>Stores the replay speed.</summary>
    [Reactive]
    private ReplaySpeed _speed = ReplaySpeed.Original;

    /// <summary>Stores the text added in front of every topic.</summary>
    [Reactive]
    private string _topicPrefix = string.Empty;

    /// <summary>Stores whether retained messages are published with the retain flag.</summary>
    [Reactive]
    private bool _keepsRetain = true;

    /// <summary>Stores whether a replay is running.</summary>
    [Reactive]
    private bool _isRunning;

    /// <summary>Stores the progress or the outcome.</summary>
    [Reactive]
    private string _status = string.Empty;

    /// <summary>Gets the available speeds.</summary>
    public IReadOnlyList<ReplaySpeed> Speeds { get; } = ReplaySpeed.All;

    /// <inheritdoc/>
    public void Dispose()
    {
        Stop();
        _cancellation?.Dispose();
    }

    /// <summary>Stops the current replay.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Stop() => _cancellation?.Cancel();

    /// <summary>Shows the progress of the current replay.</summary>
    internal void Refresh()
    {
        if (!IsRunning)
        {
            return;
        }

        var progress = Volatile.Read(ref _progress);
        var pause = progress.Pause > TimeSpan.FromSeconds(1) ? $" Waiting {RateText.FormatTime(progress.Pause)} for the next message." : string.Empty;
        Status = $"{progress.Sent:N0} of {progress.Total:N0} messages sent.{DescribeFailures(progress)}{pause}";
    }

    /// <summary>Publishes messages until the end or until the user stops the replay. A second call during a replay does nothing.</summary>
    /// <param name="messages">The messages in the order of their time.</param>
    /// <returns>A task that completes when the replay has ended.</returns>
    internal async Task RunAsync(IReadOnlyList<StoredMessage> messages)
    {
        if (IsRunning)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        _progress = ReplayProgress.None;
        IsRunning = true;
        var version = context.Session.LastConnect?.Options.ProtocolVersion ?? MqttProtocolVersion.V500;
        var options = new ReplayOptions(Speed.Factor, TopicPrefix, KeepsRetain, version);
        var token = cancellation.Token;
        try
        {
            var result = await Task.Run(
                () => _replayer.RunAsync(messages, options, progress => Volatile.Write(ref _progress, progress), token),
                CancellationToken.None).ConfigureAwait(true);
            Finish(
                result.Failed == 0 ? ToolkitLogLevel.Info : ToolkitLogLevel.Warning,
                $"The replay has ended. {result.Sent:N0} of {result.Total:N0} messages were sent.{DescribeFailures(result)}");
        }
        catch (Exception exception)
        {
            var isStopped = token.IsCancellationRequested;
            Finish(
                isStopped ? ToolkitLogLevel.Info : ToolkitLogLevel.Error,
                $"The replay was stopped after {_progress.Sent:N0} of {messages.Count:N0} messages.{(isStopped ? string.Empty : $" {exception.Message}")}");
        }
        finally
        {
            _cancellation = null;
            IsRunning = false;
        }
    }

    /// <summary>Describes the messages that could not be published.</summary>
    /// <param name="progress">The state of the replay.</param>
    /// <returns>The text, or an empty text without failures.</returns>
    private static string DescribeFailures(ReplayProgress progress) =>
        progress.Failed == 0 ? string.Empty : $" {progress.Failed:N0} failed. {progress.Problem}";

    /// <summary>Shows and logs the outcome.</summary>
    /// <param name="level">The importance of the log entry.</param>
    /// <param name="outcome">The outcome.</param>
    private void Finish(ToolkitLogLevel level, string outcome)
    {
        Status = outcome;
        context.Log.Add(level, "Replay", outcome);
    }
}
