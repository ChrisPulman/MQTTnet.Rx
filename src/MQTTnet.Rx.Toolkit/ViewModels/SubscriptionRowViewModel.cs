// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows one subscription of the current session.</summary>
/// <param name="entry">The subscription.</param>
/// <param name="remove">Removes a topic filter.</param>
internal sealed partial class SubscriptionRowViewModel(SubscriptionEntry entry, Func<string, Task> remove) : ViewModelBase
{
    /// <summary>Stores the number of messages that match the filter.</summary>
    [Reactive]
    private long _matchedMessages = entry.MatchedMessages;

    /// <summary>Gets the topic filter.</summary>
    public string TopicFilter { get; } = entry.Request.TopicFilter;

    /// <summary>Gets the state and the answer of the broker.</summary>
    public string Summary { get; } = $"{entry.State}, {entry.ResultCode} (requested {entry.Request.QualityOfService})";

    /// <summary>Reads the current message count.</summary>
    internal void Refresh() => MatchedMessages = entry.MatchedMessages;

    /// <summary>Unsubscribes from the filter.</summary>
    /// <returns>The asynchronous operation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task Remove() => remove(TopicFilter);
}
