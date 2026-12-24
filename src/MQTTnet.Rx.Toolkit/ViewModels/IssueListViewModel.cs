// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.MessageChecks;
using MQTTnet.Rx.Toolkit.Monitoring;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Checks every observed message and lists the problems by check and topic.</summary>
internal sealed partial class IssueListViewModel : ViewModelBase, IDisposable
{
    /// <summary>The largest payload limit in kilobytes. MQTT cannot send larger messages.</summary>
    private const int MaximumPayloadLimit = 262_144;

    /// <summary>Stores the problems.</summary>
    private readonly IssueLog _issues = new(IssueLog.DefaultMaximumGroups);

    /// <summary>Checks the messages.</summary>
    private readonly MessageInspector _inspector;

    /// <summary>Stores the subscription to the session.</summary>
    private readonly IDisposable _subscription;

    /// <summary>Shows the problems.</summary>
    private readonly FilteredRows<IssueGroup> _table = new(static group => $"{group.Kind}\0{group.Topic}");

    /// <summary>Stores the topic filter or a part of the topic.</summary>
    [Reactive]
    private string _topicFilter = string.Empty;

    /// <summary>Stores whether topics that differ from naming conventions are listed.</summary>
    [Reactive]
    private bool _showsConventions = true;

    /// <summary>Stores the selected row.</summary>
    [Reactive]
    private LiveRow<IssueGroup>? _selected;

    /// <summary>Stores the number of problems.</summary>
    [Reactive]
    private string _summary = string.Empty;

    /// <summary>Stores why the list is empty, or an empty text.</summary>
    [Reactive]
    private string _emptyNote = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="IssueListViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal IssueListViewModel(ToolkitContext context)
    {
        _inspector = new(_issues, MessageInspector.DefaultMaximumTopics);
        _subscription = context.Session.Messages.SubscribePrimitives(_inspector.Inspect);
        PropertyChanged += OnFilterChanged;
        Refresh();
    }

    /// <summary>Gets the largest payload limit in kilobytes.</summary>
    public int MaximumLimit { get; } = MaximumPayloadLimit;

    /// <summary>Gets or sets the payload size in kilobytes above which a message is listed.</summary>
    public int PayloadLimit
    {
        get => _inspector.PayloadLimit / MessageInspector.BytesPerKilobyte;
        set
        {
            _inspector.PayloadLimit = Math.Clamp(value, 1, MaximumPayloadLimit) * MessageInspector.BytesPerKilobyte;
            this.RaisePropertyChanged();
        }
    }

    /// <summary>Gets the listed problems, starting with the most important ones.</summary>
    public RowCollection<LiveRow<IssueGroup>> Rows => _table.Rows;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscription.Dispose();

    /// <summary>Removes every problem from the list.</summary>
    [ReactiveCommand]
    internal void Clear()
    {
        _issues.Clear();
        _table.Clear();
        Refresh();
    }

    /// <summary>Shows the current problems. The visible view calls it several times per second.</summary>
    internal void Refresh()
    {
        var report = _issues.Read();
        var pattern = new TopicPattern(TopicFilter);
        List<IssueGroup> visible = [];
        for (var severity = IssueSeverity.Error; severity >= IssueSeverity.Hint; severity--)
        {
            foreach (var group in report.Groups)
            {
                if (group.Severity == severity && (ShowsConventions || !group.Kind.IsConvention) && pattern.Matches(group.Topic))
                {
                    visible.Add(group);
                }
            }
        }

        _table.Update(visible);
        Summary = Describe(report);
        EmptyNote = (visible.Count, report.Groups.Count) switch
        {
            (> 0, _) => string.Empty,
            (_, > 0) => "No problem matches the filter.",
            _ => "No problems found in the observed messages.",
        };
    }

    /// <summary>Counts the problems by importance.</summary>
    /// <param name="report">The problems.</param>
    /// <returns>The text.</returns>
    private static string Describe(IssueReport report)
    {
        var counts = new int[(int)IssueSeverity.Error + 1];
        foreach (var group in report.Groups)
        {
            counts[(int)group.Severity]++;
        }

        var unlisted = report.UnlistedCount == 0 ? string.Empty : $" The list is full. {report.UnlistedCount:N0} more findings are not listed.";
        return $"Errors: {counts[(int)IssueSeverity.Error]:N0}. Warnings: {counts[(int)IssueSeverity.Warning]:N0}. Hints: {counts[(int)IssueSeverity.Hint]:N0}.{unlisted}";
    }

    /// <summary>Applies a changed filter.</summary>
    /// <param name="sender">The list.</param>
    /// <param name="change">The changed property.</param>
    private void OnFilterChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is nameof(TopicFilter) or nameof(ShowsConventions))
        {
            Refresh();
        }
    }
}
