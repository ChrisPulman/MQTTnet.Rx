// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows the observed topics as a tree of limited size.</summary>
/// <param name="maximumNodes">The largest number of topic levels.</param>
internal sealed class TopicTreeViewModel(int maximumNodes)
{
    /// <summary>Stores the root node.</summary>
    private readonly TopicNodeViewModel _root = new("topics", string.Empty, isRoot: true);

    /// <summary>Counts the nodes below the root.</summary>
    private int _nodeCount;

    /// <summary>Gets the collection that contains the root node.</summary>
    internal ObservableCollection<TopicNodeViewModel> Nodes => field ??= [_root];

    /// <summary>Removes every observed topic.</summary>
    internal void Clear()
    {
        _root.Clear();
        _nodeCount = 0;
    }

    /// <summary>Stores a message on the node of its topic.</summary>
    /// <param name="message">The message.</param>
    /// <returns><see langword="true"/> unless the topic is new and the tree is full.</returns>
    internal bool Record(ReceivedMqttMessage message)
    {
        var current = _root;
        foreach (var segment in message.Topic.Split('/'))
        {
            if (!current.TryGet(segment, out var child))
            {
                if (_nodeCount >= maximumNodes)
                {
                    return false;
                }

                child = current.GetOrAdd(segment);
                _nodeCount++;
            }

            current = child;
        }

        current.LastPayload = message.Payload;
        current.LastSeen = message.Timestamp;
        current.MessageCount++;
        return true;
    }
}
