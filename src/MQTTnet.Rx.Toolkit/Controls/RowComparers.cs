// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.MessageChecks;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Statistics;
using MQTTnet.Rx.Toolkit.ViewModels;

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

    /// <summary>Gets the order of messages by publisher.</summary>
    public static IComparer MessageClient { get; } = new RowComparer<StoredMessage>(static (x, y) => CompareText(x.Client, y.Client));

    /// <summary>Gets the order of messages by the place where they were observed.</summary>
    public static IComparer MessageOrigin { get; } = new RowComparer<StoredMessage>(static (x, y) => x.Origin.CompareTo(y.Origin));

    /// <summary>Gets the order of messages by payload.</summary>
    public static IComparer MessagePayload { get; } = new RowComparer<StoredMessage>(static (x, y) => CompareText(x.Preview, y.Preview));

    /// <summary>Gets the order of messages by quality of service.</summary>
    public static IComparer MessageQualityOfService { get; } = new RowComparer<StoredMessage>(static (x, y) => x.QualityOfService.CompareTo(y.QualityOfService));

    /// <summary>Gets the order of messages by retain flag.</summary>
    public static IComparer MessageRetain { get; } = new RowComparer<StoredMessage>(static (x, y) => x.Message.Retain.CompareTo(y.Message.Retain));

    /// <summary>Gets the order of messages by payload size.</summary>
    public static IComparer MessageSize { get; } = new RowComparer<StoredMessage>(static (x, y) => x.Message.PayloadBytes.CompareTo(y.Message.PayloadBytes));

    /// <summary>Gets the order of messages by time.</summary>
    public static IComparer MessageTime { get; } = new RowComparer<StoredMessage>(static (x, y) => x.Message.Timestamp.CompareTo(y.Message.Timestamp));

    /// <summary>Gets the order of messages by topic.</summary>
    public static IComparer MessageTopic { get; } = new RowComparer<StoredMessage>(static (x, y) => CompareText(x.Message.Topic, y.Message.Topic));

    /// <summary>Gets the order of issues by number of messages.</summary>
    public static IComparer IssueCount { get; } = CreateLive<IssueGroup>(static (x, y) => x.Count.CompareTo(y.Count));

    /// <summary>Gets the order of issues by detail.</summary>
    public static IComparer IssueDetail { get; } = CreateLive<IssueGroup>(static (x, y) => CompareText(x.Detail, y.Detail));

    /// <summary>Gets the order of issues by first message.</summary>
    public static IComparer IssueFirstSeen { get; } = CreateLive<IssueGroup>(static (x, y) => x.FirstSeen.CompareTo(y.FirstSeen));

    /// <summary>Gets the order of issues by check.</summary>
    public static IComparer IssueKind { get; } = CreateLive<IssueGroup>(static (x, y) => CompareText(x.KindName, y.KindName));

    /// <summary>Gets the order of issues by newest message.</summary>
    public static IComparer IssueLastSeen { get; } = CreateLive<IssueGroup>(static (x, y) => x.LastSeen.CompareTo(y.LastSeen));

    /// <summary>Gets the order of issues by importance.</summary>
    public static IComparer IssueSeverity { get; } = CreateLive<IssueGroup>(static (x, y) => x.Severity.CompareTo(y.Severity));

    /// <summary>Gets the order of issues by topic.</summary>
    public static IComparer IssueTopic { get; } = CreateLive<IssueGroup>(static (x, y) => CompareText(x.Topic, y.Topic));

    /// <summary>Gets the order of topics by average payload size.</summary>
    public static IComparer TrafficAverageSize { get; } = CreateLive<TopicTraffic>(static (x, y) => x.AverageSize.CompareTo(y.AverageSize));

    /// <summary>Gets the order of topics by number of messages.</summary>
    public static IComparer TrafficCount { get; } = CreateLive<TopicTraffic>(static (x, y) => x.Count.CompareTo(y.Count));

    /// <summary>Gets the order of topics by usual interval.</summary>
    public static IComparer TrafficInterval { get; } = CreateLive<TopicTraffic>(static (x, y) => Nullable.Compare(x.Interval, y.Interval));

    /// <summary>Gets the order of topics by newest payload size.</summary>
    public static IComparer TrafficLastSize { get; } = CreateLive<TopicTraffic>(static (x, y) => x.LastSize.CompareTo(y.LastSize));

    /// <summary>Gets the order of topics by largest payload size.</summary>
    public static IComparer TrafficMaximumSize { get; } = CreateLive<TopicTraffic>(static (x, y) => x.MaximumSize.CompareTo(y.MaximumSize));

    /// <summary>Gets the order of topics by message rate.</summary>
    public static IComparer TrafficRate { get; } = CreateLive<TopicTraffic>(static (x, y) => x.Rate.CompareTo(y.Rate));

    /// <summary>Gets the order of topics by silence. Active topics come first.</summary>
    public static IComparer TrafficSilence { get; } = CreateLive<TopicTraffic>(static (x, y) => Nullable.Compare(x.Silence, y.Silence));

    /// <summary>Gets the order of topics by newest message.</summary>
    public static IComparer TrafficTime { get; } = CreateLive<TopicTraffic>(static (x, y) => x.LastSeen.CompareTo(y.LastSeen));

    /// <summary>Gets the order of topics by name.</summary>
    public static IComparer TrafficTopic { get; } = CreateLive<TopicTraffic>(static (x, y) => CompareText(x.Topic, y.Topic));

    /// <summary>Gets the order of topics by newest value.</summary>
    public static IComparer TrafficValue { get; } = CreateLive<TopicTraffic>(static (x, y) => CompareText(x.LastValue, y.LastValue));

    /// <summary>Compares text in the order of the user's language.</summary>
    /// <param name="x">The first text.</param>
    /// <param name="y">The second text.</param>
    /// <returns>The order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CompareText(string x, string y) => string.Compare(x, y, StringComparison.CurrentCulture);

    /// <summary>Creates the order of rows with changing values.</summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="compare">Compares the values.</param>
    /// <returns>The order.</returns>
    private static RowComparer<LiveRow<T>> CreateLive<T>(Comparison<T> compare)
        where T : class => new((x, y) => compare(x.Data, y.Data));
}
