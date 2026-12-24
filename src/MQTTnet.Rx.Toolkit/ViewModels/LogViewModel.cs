// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Keeps the newest log entries. Members must be used on the UI thread.</summary>
/// <param name="timeProvider">The clock used for new entries.</param>
internal sealed partial class LogViewModel(TimeProvider timeProvider) : ViewModelBase
{
    /// <summary>Stores the maximum number of entries.</summary>
    internal const int MaximumEntries = 800;

    /// <summary>Stores the number of packet entries kept while other entries need the space.</summary>
    internal const int ReservedTraceEntries = 200;

    /// <summary>Stores whether packet entries are added.</summary>
    [Reactive]
    private bool _isPacketTraceEnabled = true;

    /// <summary>Gets the entries, starting with the newest.</summary>
    public ObservableCollection<MqttLogEntry> Entries { get; } = [];

    /// <summary>Gets the current local time.</summary>
    internal DateTimeOffset Now => timeProvider.GetLocalNow();

    /// <summary>Adds an entry with the current time.</summary>
    /// <param name="level">The importance of the entry.</param>
    /// <param name="source">The component that creates the entry.</param>
    /// <param name="message">The entry text.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Add(ToolkitLogLevel level, string source, string message) =>
        Add(new(Now, level, source, message));

    /// <summary>Adds an entry and removes the oldest one when the list is full. Packet entries do not displace the last other entries.</summary>
    /// <param name="entry">The entry.</param>
    internal void Add(MqttLogEntry entry)
    {
        if (entry.Level == ToolkitLogLevel.Trace && !IsPacketTraceEnabled)
        {
            return;
        }

        Entries.Insert(0, entry);
        if (Entries.Count > MaximumEntries)
        {
            Entries.RemoveAt(FindDisplaced());
        }
    }

    /// <summary>Finds the entry that makes room for a new one.</summary>
    /// <returns>The index of the entry.</returns>
    private int FindDisplaced()
    {
        var oldestTrace = 0;
        var oldestOther = 0;
        var traces = 0;
        for (var index = 0; index < Entries.Count; index++)
        {
            if (Entries[index].Level == ToolkitLogLevel.Trace)
            {
                oldestTrace = index;
                traces++;
            }
            else
            {
                oldestOther = index;
            }
        }

        return traces > ReservedTraceEntries ? oldestTrace : oldestOther;
    }
}
