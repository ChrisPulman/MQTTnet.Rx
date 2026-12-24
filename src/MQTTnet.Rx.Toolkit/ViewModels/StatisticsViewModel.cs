// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.Statistics;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows how many messages arrive, on which topics, and which topics became silent.</summary>
internal sealed partial class StatisticsViewModel : ViewModelBase, IDisposable
{
    /// <summary>Counts the messages.</summary>
    private readonly TrafficStatistics _statistics;

    /// <summary>Stores the subscription to the session.</summary>
    private readonly IDisposable _subscription;

    /// <summary>Shows the topics.</summary>
    private readonly FilteredRows<TopicTraffic> _table = new(static topic => topic.Topic);

    /// <summary>Stores the place whose messages are shown.</summary>
    [Reactive]
    private Choice<MessageOrigin> _origin;

    /// <summary>Stores the topic filter or a part of the topic.</summary>
    [Reactive]
    private string _topicFilter = string.Empty;

    /// <summary>Stores whether only silent topics are listed.</summary>
    [Reactive]
    private bool _showsSilentOnly;

    /// <summary>Stores the longest expected silence in seconds, or zero to derive it from the usual interval of each topic.</summary>
    [Reactive]
    private int _silenceLimit;

    /// <summary>Stores the selected row.</summary>
    [Reactive]
    private LiveRow<TopicTraffic>? _selected;

    /// <summary>Stores the current message rate.</summary>
    [Reactive]
    private string _messageRate = string.Empty;

    /// <summary>Stores the current byte rate.</summary>
    [Reactive]
    private string _byteRate = string.Empty;

    /// <summary>Stores the total number of messages and bytes.</summary>
    [Reactive]
    private string _totals = string.Empty;

    /// <summary>Stores the number of messages of each second.</summary>
    [Reactive]
    private IReadOnlyList<double> _messageHistory = [];

    /// <summary>Stores the number of payload bytes of each second.</summary>
    [Reactive]
    private IReadOnlyList<double> _byteHistory = [];

    /// <summary>Stores the number of topics.</summary>
    [Reactive]
    private string _summary = string.Empty;

    /// <summary>Stores why the table is empty, or an empty text.</summary>
    [Reactive]
    private string _emptyNote = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="StatisticsViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal StatisticsViewModel(ToolkitContext context)
    {
        _origin = Origins[0];
        _statistics = new(context.TimeProvider, TrafficStatistics.DefaultMaximumTopics);
        _subscription = context.Session.Messages.SubscribePrimitives(_statistics.Add);
        PropertyChanged += OnFilterChanged;
        Refresh();
    }

    /// <summary>Gets the places where messages are counted.</summary>
    public IReadOnlyList<Choice<MessageOrigin>> Origins { get; } =
        [new("Toolkit client", MessageOrigin.Client), new("Embedded broker", MessageOrigin.Broker)];

    /// <summary>Gets the listed topics.</summary>
    public RowCollection<LiveRow<TopicTraffic>> Rows => _table.Rows;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscription.Dispose();

    /// <summary>Shows the current numbers. The visible view calls it once per second.</summary>
    internal void Refresh()
    {
        TimeSpan? limit = SilenceLimit > 0 ? TimeSpan.FromSeconds(SilenceLimit) : null;
        var reading = _statistics.Read(Origin.Value.GetValueOrDefault(), limit);
        var pattern = new TopicPattern(TopicFilter);
        List<TopicTraffic> visible = [];
        var silent = 0;
        foreach (var topic in reading.Topics)
        {
            silent += topic.IsSilent ? 1 : 0;
            if ((topic.IsSilent || !ShowsSilentOnly) && pattern.Matches(topic.Topic))
            {
                visible.Add(topic);
            }
        }

        _table.Update(visible);
        MessageHistory = reading.MessageHistory;
        ByteHistory = reading.ByteHistory;
        MessageRate = $"{RateText.FormatCount(reading.MessageRate)} messages/s";
        ByteRate = $"{RateText.FormatBytes(reading.ByteRate)}/s";
        Totals = $"{reading.Count:N0} messages with {RateText.FormatBytes(reading.Bytes)} of payload. Highest: {reading.PeakMessages:N0} messages in one second.";
        var unlisted = reading.UnlistedCount == 0 ? string.Empty : $" The table is full. {reading.UnlistedCount:N0} messages on other topics are only part of the totals.";
        Summary = $"{visible.Count:N0} of {reading.Topics.Count:N0} topics shown, {silent:N0} silent.{unlisted}";
        EmptyNote = (visible.Count, reading.Topics.Count) switch
        {
            (> 0, _) => string.Empty,
            (_, > 0) => "No topic matches the filter.",
            _ when Origin.Value == MessageOrigin.Broker => "The embedded broker has not received a message yet.",
            _ => "The Toolkit client has not received a message yet. Connect and subscribe to a topic filter.",
        };
    }

    /// <summary>Applies a changed selection.</summary>
    /// <param name="sender">The statistics.</param>
    /// <param name="change">The changed property.</param>
    private void OnFilterChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is nameof(Origin) or nameof(TopicFilter) or nameof(ShowsSilentOnly) or nameof(SilenceLimit))
        {
            Refresh();
        }
    }

    /// <summary>Starts all counters again.</summary>
    [ReactiveCommand]
    private void Reset()
    {
        _statistics.Reset();
        _table.Clear();
        Refresh();
    }
}
