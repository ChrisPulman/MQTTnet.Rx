// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Platform.Storage;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Latency;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Packets;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Measures repeatedly how long the broker needs to answer.</summary>
internal sealed partial class LatencyViewModel : ViewModelBase, IDisposable
{
    /// <summary>The number of listed measurements.</summary>
    internal const int MaximumSamples = 500;

    /// <summary>The number of answers that the statistics cover.</summary>
    internal const int StatisticsWindow = 1_000;

    /// <summary>The time after which an answer counts as lost.</summary>
    internal static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(5);

    /// <summary>Ends a measurement when the client disconnects.</summary>
    private readonly IDisposable _connection;

    /// <summary>Stores the shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Collects the durations of the current measurement.</summary>
    private DurationStatistics _durations = new(StatisticsWindow);

    /// <summary>Counts the missing answers of the current measurement.</summary>
    private long _lost;

    /// <summary>Ends the current measurement.</summary>
    private CancellationTokenSource? _stop;

    /// <summary>Describes why the current measurement ends.</summary>
    private string _stopReason = string.Empty;

    /// <summary>Stores the pause between two measurements in milliseconds.</summary>
    [Reactive]
    private int _intervalMilliseconds = 1_000;

    /// <summary>Stores whether a measurement is running.</summary>
    [Reactive]
    private bool _isRunning;

    /// <summary>Stores the size of a message payload in bytes.</summary>
    [Reactive]
    private int _payloadSize = 32;

    /// <summary>Stores the selected exchange.</summary>
    [Reactive]
    private SelectorItem<MqttQualityOfServiceLevel?>? _selectedMethod;

    /// <summary>Stores the results.</summary>
    [Reactive]
    private IReadOnlyList<PacketField> _statistics = [];

    /// <summary>Stores the state of the measurement.</summary>
    [Reactive]
    private string _status = $"Connect the client, then start a measurement. A round trip uses a private topic below {LatencyProbe.TopicPrefix}.";

    /// <summary>Initializes a new instance of the <see cref="LatencyViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal LatencyViewModel(ToolkitContext context)
    {
        _context = context;
        _selectedMethod = Methods[0];
        _connection = context.Session.Connection.SubscribePrimitives(change =>
        {
            // A lost connection does not end the measurement, because the answers show when the broker is back.
            if (change is { State: ConnectionState.Disconnected, Reason: nameof(MqttClientDisconnectReason.NormalDisconnection) })
            {
                context.Ui.Post(() => End("Stopped, because the client disconnected."));
            }
        });
        ShowStatistics();
    }

    /// <summary>Gets the exchanges that can be measured.</summary>
    public IReadOnlyList<SelectorItem<MqttQualityOfServiceLevel?>> Methods { get; } =
    [
        new("Ping", null),
        new("Round trip with QoS 0", MqttQualityOfServiceLevel.AtMostOnce),
        new("Round trip with QoS 1", MqttQualityOfServiceLevel.AtLeastOnce),
        new("Round trip with QoS 2", MqttQualityOfServiceLevel.ExactlyOnce),
    ];

    /// <summary>Gets the measurements, starting with the newest.</summary>
    public RowCollection<LatencySample> Samples { get; } = [];

    /// <inheritdoc/>
    public void Dispose()
    {
        _stop?.Cancel();
        _stop?.Dispose();
        _connection.Dispose();
    }

    /// <summary>Saves the listed measurements.</summary>
    /// <param name="storage">Shows the file dialog.</param>
    /// <returns>A task that completes when the export has ended.</returns>
    [ReactiveCommand]
    private Task ExportAsync(IStorageProvider storage)
    {
        LatencySample[] samples = [.. Samples];
        Array.Reverse(samples);
        return _context.ExportAsync(storage, "latency", LatencyTable.Create(samples));
    }

    /// <summary>Starts a measurement and removes the results of the measurement before it.</summary>
    /// <returns>A task that completes when the measurement has ended.</returns>
    [ReactiveCommand]
    private async Task StartAsync()
    {
        if (_stop is not null)
        {
            return;
        }

        var stop = new CancellationTokenSource();
        _stop = stop;
        _durations = new(StatisticsWindow);
        _lost = 0;
        Samples.Clear();
        ShowStatistics();
        IsRunning = true;
        var method = SelectedMethod ?? Methods[0];
        Status = $"{method.Text}, started at {_context.TimeProvider.GetLocalNow().ToString("HH:mm:ss", CultureInfo.InvariantCulture)}. The numbers cover the latest {StatisticsWindow} answers.";
        var failure = await RunAsync(method.Value, PayloadSize, TimeSpan.FromMilliseconds(IntervalMilliseconds), stop.Token).ConfigureAwait(false);
        _context.Ui.Post(() =>
        {
            _stop = null;
            stop.Dispose();
            IsRunning = false;
            Status = failure is null ? _stopReason : $"The measurement could not start. {failure}";
        });
    }

    /// <summary>Ends the measurement and keeps its results.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Stop() => End("Stopped.");

    /// <summary>Ends the measurement and keeps its results.</summary>
    /// <param name="reason">The final state in words.</param>
    private void End(string reason)
    {
        if (_stop is not { } stop)
        {
            return;
        }

        _stopReason = reason;
        stop.Cancel();
    }

    /// <summary>Formats a duration of the statistics.</summary>
    /// <param name="duration">The duration.</param>
    /// <returns>The duration with its unit, or a dash without any answer.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private string Format(TimeSpan duration) => _durations.Count == 0 ? "-" : DurationText.Format(duration);

    /// <summary>Measures one exchange and waits for a limited time.</summary>
    /// <param name="probe">The prepared probe.</param>
    /// <param name="number">The number of the measurement.</param>
    /// <param name="cancellationToken">Ends the measurement.</param>
    /// <returns>The result, also when the exchange failed.</returns>
    private async Task<LatencySample> MeasureAsync(LatencyProbe probe, long number, CancellationToken cancellationToken)
    {
        var timestamp = _context.TimeProvider.GetLocalNow();
        try
        {
            var duration = await RunLimitedAsync(token => probe.MeasureAsync(number, token), cancellationToken).ConfigureAwait(false);
            return new(number, timestamp, duration, "Answered");
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(number, timestamp, null, exception.Message);
        }
    }

    /// <summary>Runs an exchange that must not take longer than the limit for an answer.</summary>
    /// <param name="exchange">The exchange.</param>
    /// <param name="cancellationToken">Ends the measurement.</param>
    /// <returns>The time until the answer.</returns>
    /// <exception cref="TimeoutException">The broker did not answer in time.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task<TimeSpan> RunLimitedAsync(Func<CancellationToken, Task<TimeSpan>> exchange, CancellationToken cancellationToken) =>
        OperationDeadline.RunAsync("The exchange", AnswerLimit, _context.TimeProvider, exchange, cancellationToken);

    /// <summary>Measures until the measurement is stopped.</summary>
    /// <param name="qualityOfService">The quality of service of the messages, or null to send PINGREQ.</param>
    /// <param name="payloadSize">The size of a payload in bytes.</param>
    /// <param name="interval">The pause between two measurements.</param>
    /// <param name="cancellationToken">Ends the measurement.</param>
    /// <returns>The failure that prevented the start, or null when the measurement was stopped.</returns>
    private async Task<string?> RunAsync(MqttQualityOfServiceLevel? qualityOfService, int payloadSize, TimeSpan interval, CancellationToken cancellationToken)
    {
        try
        {
            var probe = new LatencyProbe(_context.Session, _context.TimeProvider, qualityOfService, payloadSize);
            await using (probe.ConfigureAwait(false))
            {
                await RunLimitedAsync(probe.PrepareAsync, cancellationToken).ConfigureAwait(false);
                var number = 0L;
                do
                {
                    number++;
                    var sample = await MeasureAsync(probe, number, cancellationToken).ConfigureAwait(false);
                    _context.Ui.Enqueue(() => Show(sample));
                    await Task.Delay(interval, _context.TimeProvider, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                }
                while (!cancellationToken.IsCancellationRequested);
            }

            return null;
        }
        catch (Exception exception)
        {
            // Stopping cancels a running exchange.
            return cancellationToken.IsCancellationRequested ? null : exception.Message;
        }
    }

    /// <summary>Adds a result to the table and to the statistics.</summary>
    /// <param name="sample">The result.</param>
    private void Show(LatencySample sample)
    {
        Samples.Insert(0, sample);
        if (Samples.Count > MaximumSamples)
        {
            Samples.RemoveAt(MaximumSamples);
        }

        if (sample.Duration is { } duration)
        {
            _durations.Add(duration);
        }
        else
        {
            _lost++;
        }

        ShowStatistics();
    }

    /// <summary>Updates the statistics.</summary>
    private void ShowStatistics()
    {
        var summary = _durations.Summarize();
        var culture = CultureInfo.CurrentCulture;
        Statistics =
        [
            new("Answered", summary.Count.ToString("N0", culture)),
            new("Lost", _lost.ToString("N0", culture)),
            new("Minimum", Format(summary.Minimum)),
            new("Average", Format(summary.Average)),
            new("Median", Format(summary.Median)),
            new("95 % below", Format(summary.Percentile95)),
            new("99 % below", Format(summary.Percentile99)),
            new("Maximum", Format(summary.Maximum)),
            new("Jitter", Format(summary.Jitter)),
        ];
    }
}
