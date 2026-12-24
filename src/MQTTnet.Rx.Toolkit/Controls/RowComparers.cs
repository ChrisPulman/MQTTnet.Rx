// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Models;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Provides the sort order of the table columns.</summary>
internal static class RowComparers
{
    /// <summary>Gets the order of log entries by level.</summary>
    public static IComparer LogLevel { get; } = new RowComparer<MqttLogEntry>(static (x, y) => x.Level.CompareTo(y.Level));

    /// <summary>Gets the order of log entries by message.</summary>
    public static IComparer LogMessage { get; } = new RowComparer<MqttLogEntry>(static (x, y) => CompareText(x.Message, y.Message));

    /// <summary>Gets the order of log entries by source.</summary>
    public static IComparer LogSource { get; } = new RowComparer<MqttLogEntry>(static (x, y) => CompareText(x.Source, y.Source));

    /// <summary>Gets the order of log entries by time.</summary>
    public static IComparer LogTime { get; } = new RowComparer<MqttLogEntry>(static (x, y) => x.Timestamp.CompareTo(y.Timestamp));

    /// <summary>Gets the order of messages by payload.</summary>
    public static IComparer MessagePayload { get; } = new RowComparer<ReceivedMqttMessage>(static (x, y) => CompareText(x.Payload, y.Payload));

    /// <summary>Gets the order of messages by source.</summary>
    public static IComparer MessageSource { get; } = new RowComparer<ReceivedMqttMessage>(static (x, y) => CompareText(x.Source, y.Source));

    /// <summary>Gets the order of messages by time.</summary>
    public static IComparer MessageTime { get; } = new RowComparer<ReceivedMqttMessage>(static (x, y) => x.Timestamp.CompareTo(y.Timestamp));

    /// <summary>Gets the order of messages by topic.</summary>
    public static IComparer MessageTopic { get; } = new RowComparer<ReceivedMqttMessage>(static (x, y) => CompareText(x.Topic, y.Topic));

    /// <summary>Gets the order of topic issues by detail.</summary>
    public static IComparer IssueDetail { get; } = new RowComparer<TopicIssue>(static (x, y) => CompareText(x.Detail, y.Detail));

    /// <summary>Gets the order of topic issues by kind.</summary>
    public static IComparer IssueKind { get; } = new RowComparer<TopicIssue>(static (x, y) => x.Kind.CompareTo(y.Kind));

    /// <summary>Gets the order of topic issues by time.</summary>
    public static IComparer IssueTime { get; } = new RowComparer<TopicIssue>(static (x, y) => x.Timestamp.CompareTo(y.Timestamp));

    /// <summary>Gets the order of topic issues by topic.</summary>
    public static IComparer IssueTopic { get; } = new RowComparer<TopicIssue>(static (x, y) => CompareText(x.Topic, y.Topic));

    /// <summary>Compares text in the order of the user's language.</summary>
    /// <param name="x">The first text.</param>
    /// <param name="y">The second text.</param>
    /// <returns>The order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CompareText(string x, string y) => string.Compare(x, y, StringComparison.CurrentCulture);
}
