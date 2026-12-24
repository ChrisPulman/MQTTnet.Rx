// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Represents one node in the observed MQTT topic tree.</summary>
/// <param name="name">The display name for this topic node.</param>
/// <param name="fullTopic">The complete topic represented by this node.</param>
/// <param name="isRoot">Whether this node is the topic tree root rather than an observed topic level.</param>
internal sealed partial class TopicNodeViewModel(string name, string fullTopic, bool isRoot = false) : ViewModelBase
{
    /// <summary>Stores the child nodes in display order.</summary>
    private readonly ObservableCollection<TopicNodeViewModel> _children = [];

    /// <summary>Stores the child nodes keyed by topic segment.</summary>
    private readonly Dictionary<string, TopicNodeViewModel> _childrenBySegment = [with(StringComparer.Ordinal)];

    /// <summary>Stores whether child topics start at the topic tree root.</summary>
    private readonly bool _isRoot = isRoot;

    /// <summary>Stores the display name for this topic level.</summary>
    [Reactive]
    private string _name = name;

    /// <summary>Stores the full topic represented by this node.</summary>
    [Reactive]
    private string _fullTopic = fullTopic;

    /// <summary>Stores the last payload observed for this topic.</summary>
    [Reactive]
    private string _lastPayload = string.Empty;

    /// <summary>Stores the last timestamp observed for this topic.</summary>
    [Reactive]
    private DateTimeOffset? _lastSeen;

    /// <summary>Stores the number of messages observed for this topic.</summary>
    [Reactive]
    private long _messageCount;

    /// <summary>Gets the child topic levels for this node.</summary>
    public ReadOnlyObservableCollection<TopicNodeViewModel> Children => field ??= new(_children);

    /// <summary>Removes the child nodes.</summary>
    internal void Clear()
    {
        _children.Clear();
        _childrenBySegment.Clear();
    }

    /// <summary>Gets an existing child node or creates one for the supplied topic segment.</summary>
    /// <param name="childSegment">The child topic segment, including an empty segment when MQTT uses an empty level.</param>
    /// <returns>The existing or newly created child node.</returns>
    internal TopicNodeViewModel GetOrAdd(string childSegment)
    {
        if (TryGet(childSegment, out var existing))
        {
            return existing;
        }

        var childTopic = _isRoot ? childSegment : $"{FullTopic}/{childSegment}";
        var displayName = childSegment.Length == 0 ? "(empty)" : childSegment;
        var created = new TopicNodeViewModel(displayName, childTopic);
        _childrenBySegment.Add(childSegment, created);
        _children.Add(created);
        return created;
    }

    /// <summary>Finds an existing child node.</summary>
    /// <param name="childSegment">The child topic segment.</param>
    /// <param name="child">The child node, when it exists.</param>
    /// <returns><see langword="true"/> when the child exists.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryGet(string childSegment, [NotNullWhen(true)] out TopicNodeViewModel? child) =>
        _childrenBySegment.TryGetValue(childSegment, out child);
}
