// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows received messages, observed topics and topic problems.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Stores the maximum retained messages and issues.</summary>
    private const int MaximumMessages = 500;

    /// <summary>Stores the maximum number of nodes in the topic tree.</summary>
    private const int MaximumTopicNodes = 20_000;

    /// <summary>Stores the observed topic tree.</summary>
    private readonly TopicTreeViewModel _topicTree = new(MaximumTopicNodes);

    /// <summary>Tracks whether the user knows that the topic tree is full.</summary>
    private bool _isTopicLimitReported;

    /// <summary>Stores the current message search text.</summary>
    [Reactive]
    private string _messageSearch = string.Empty;

    /// <summary>Stores the selected received MQTT message.</summary>
    private ReceivedMqttMessage? _selectedMessage;

    /// <summary>Stores the selected or manually entered MQTT topic.</summary>
    [Reactive]
    private string _selectedTopic = string.Empty;

    /// <summary>Stores the selected topic tree node.</summary>
    private TopicNodeViewModel? _selectedTopicNode;

    /// <summary>Gets retained received MQTT messages.</summary>
    public ObservableCollection<ReceivedMqttMessage> Messages { get; } = [];

    /// <summary>Gets or sets the selected received MQTT message.</summary>
    public ReceivedMqttMessage? SelectedMessage
    {
        get => _selectedMessage;
        set
        {
            var changed = !EqualityComparer<ReceivedMqttMessage?>.Default.Equals(_selectedMessage, value);
            _ = this.RaiseAndSetIfChanged(ref _selectedMessage, value);
            if (changed && value is not null)
            {
                SelectedTopicNode = null;
            }
        }
    }

    /// <summary>Gets or sets the selected topic tree node.</summary>
    public TopicNodeViewModel? SelectedTopicNode
    {
        get => _selectedTopicNode;
        set
        {
            var changed = !EqualityComparer<TopicNodeViewModel?>.Default.Equals(_selectedTopicNode, value);
            _ = this.RaiseAndSetIfChanged(ref _selectedTopicNode, value);
            if (changed && value is not null)
            {
                SelectedMessage = null;
            }
        }
    }

    /// <summary>Gets the observed MQTT topic tree.</summary>
    public ObservableCollection<TopicNodeViewModel> Topics => _topicTree.Nodes;

    /// <summary>Gets retained topic and payload issues.</summary>
    public ObservableCollection<TopicIssue> TopicIssues { get; } = [];

    /// <summary>Clears retained messages, issues, and observed topic nodes.</summary>
    [ReactiveCommand]
    private void ClearMessages()
    {
        Messages.Clear();
        TopicIssues.Clear();
        _topicTree.Clear();
        _isTopicLimitReported = false;
        SelectedMessage = null;
        SelectedTopicNode = null;
    }

    /// <summary>Gets the topic selected in the tree or in the message list.</summary>
    /// <returns>The topic, or null when nothing is selected.</returns>
    private string? GetSelectedTopic() =>
        SelectedTopicNode is { FullTopic.Length: > 0 } node ? node.FullTopic : SelectedMessage?.Topic;

    /// <summary>Determines whether a message matches the current search text.</summary>
    /// <param name="message">The received MQTT message.</param>
    /// <returns><see langword="true"/> when the message should be shown.</returns>
    private bool MatchesSearch(ReceivedMqttMessage message) =>
        string.IsNullOrWhiteSpace(MessageSearch)
        || message.Topic.Contains(MessageSearch, StringComparison.OrdinalIgnoreCase)
        || message.Payload.Contains(MessageSearch, StringComparison.OrdinalIgnoreCase);

    /// <summary>Shows a message in the tree, on its dashboard tile and in the message list.</summary>
    /// <param name="message">The received MQTT message.</param>
    private void ShowMessage(ReceivedMqttMessage message)
    {
        if (!_topicTree.Record(message) && !_isTopicLimitReported)
        {
            _isTopicLimitReported = true;
            Log.Add(ToolkitLogLevel.Warning, "Topics", $"The topic tree is full at {MaximumTopicNodes} topic levels. Clear it to show new topics.");
        }

        UpdateDashboard(message);
        if (!MatchesSearch(message))
        {
            return;
        }

        Messages.Insert(0, message);
        Trim(Messages, MaximumMessages);
        if (SelectedMessage is null && SelectedTopicNode is null)
        {
            SelectedMessage = message;
        }
    }

    /// <summary>Shows a topic or payload problem.</summary>
    /// <param name="issue">The detected problem.</param>
    private void ShowTopicIssue(TopicIssue issue)
    {
        TopicIssues.Insert(0, issue);
        Trim(TopicIssues, MaximumMessages);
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
