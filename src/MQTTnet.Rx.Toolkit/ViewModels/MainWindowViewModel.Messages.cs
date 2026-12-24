// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows received messages and observed topics.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Stores the maximum number of nodes in the topic tree.</summary>
    private const int MaximumTopicNodes = 20_000;

    /// <summary>Stores the observed topic tree.</summary>
    private readonly TopicTreeViewModel _topicTree = new(MaximumTopicNodes);

    /// <summary>Tracks whether the user knows that the topic tree is full.</summary>
    private bool _isTopicLimitReported;

    /// <summary>Stores whether the Messages tab is open.</summary>
    [Reactive]
    private bool _isMessagesTabOpen;

    /// <summary>Stores the selected or manually entered MQTT topic.</summary>
    [Reactive]
    private string _selectedTopic = string.Empty;

    /// <summary>Stores the selected topic tree node.</summary>
    private TopicNodeViewModel? _selectedTopicNode;

    /// <summary>Gets the recorded messages.</summary>
    public MessageHistoryViewModel History { get; } = context.Own(new MessageHistoryViewModel(context));

    /// <summary>Gets or sets the selected topic tree node. The message list then shows the topics of this branch.</summary>
    public TopicNodeViewModel? SelectedTopicNode
    {
        get => _selectedTopicNode;
        set
        {
            if (ReferenceEquals(_selectedTopicNode, value))
            {
                return;
            }

            _ = this.RaiseAndSetIfChanged(ref _selectedTopicNode, value);
            ShowBranch(value);
        }
    }

    /// <summary>Gets the observed MQTT topic tree.</summary>
    public ObservableCollection<TopicNodeViewModel> Topics => _topicTree.Nodes;

    /// <summary>Clears the recorded messages, the issues and the topic tree.</summary>
    [ReactiveCommand]
    private void ClearMessages()
    {
        History.Clear();
        Issues.Clear();
        _topicTree.Clear();
        _isTopicLimitReported = false;
        SelectedTopicNode = null;
    }

    /// <summary>Gets the topic selected in the tree or in the message list.</summary>
    /// <returns>The topic, or null when nothing is selected.</returns>
    private string? GetSelectedTopic() =>
        SelectedTopicNode is { FullTopic.Length: > 0 } node ? node.FullTopic : History.Selected?.Message.Topic;

    /// <summary>Clears the selection in the topic tree when a message is selected.</summary>
    /// <param name="sender">The message list.</param>
    /// <param name="change">The changed property.</param>
    private void OnHistoryChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(MessageHistoryViewModel.Selected) && History.Selected is not null)
        {
            SelectedTopicNode = null;
        }
    }

    /// <summary>Shows a message in the tree and on its dashboard tile.</summary>
    /// <param name="observed">The observed message.</param>
    private void ShowMessage(ObservedMessage observed)
    {
        if (!_topicTree.Record(observed) && !_isTopicLimitReported)
        {
            _isTopicLimitReported = true;
            Log.Add(ToolkitLogLevel.Warning, "Topics", $"The topic tree is full at {MaximumTopicNodes} topic levels. Clear it to show new topics.");
        }

        UpdateDashboard(observed.Message);
    }

    /// <summary>Lists the messages of a branch of the topic tree.</summary>
    /// <param name="node">The node of the branch, or null to keep the current list.</param>
    private void ShowBranch(TopicNodeViewModel? node)
    {
        if (node is null)
        {
            return;
        }

        History.Selected = null;
        History.Filter.Topic = ReferenceEquals(node, Topics[0]) ? string.Empty : TopicPattern.ForBranch(node.FullTopic);
    }

    /// <summary>Opens the Messages tab with the messages of a topic and its subtopics.</summary>
    /// <param name="topic">The topic, or an empty text for all messages.</param>
    [ReactiveCommand]
    private void ShowMessages(string? topic)
    {
        History.Filter.Reset();
        History.Filter.Topic = string.IsNullOrEmpty(topic) ? string.Empty : TopicPattern.ForBranch(topic);
        IsMessagesTabOpen = true;
    }

    /// <summary>Copies the selected topic into publish and subscribe editors.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void UseSelectedTopic() => UseTopic(GetSelectedTopic());

    /// <summary>Copies a topic into the publish and subscribe editors.</summary>
    /// <param name="topic">The topic, or null when nothing is selected.</param>
    [ReactiveCommand]
    private void UseTopic(string? topic)
    {
        if (string.IsNullOrWhiteSpace(topic))
        {
            return;
        }

        SelectedTopic = topic;
        Publisher.Topic = topic;
        Subscription.TopicFilter = topic;
    }
}
