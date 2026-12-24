// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using MQTTnet.Rx.Toolkit.Hosting;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Provides the sort order of the columns of the embedded broker tables.</summary>
internal static class BrokerRowComparers
{
    /// <summary>Gets the order of clients by address.</summary>
    public static IComparer ClientAddress { get; } = LiveRowComparer<BrokerClientInfo>.ByText(static client => client.Address);

    /// <summary>Gets the order of clients by the bytes received from them.</summary>
    public static IComparer ClientBytesReceived { get; } = LiveRowComparer<BrokerClientInfo>.ByValue(static client => client.BytesReceived);

    /// <summary>Gets the order of clients by the bytes sent to them.</summary>
    public static IComparer ClientBytesSent { get; } = LiveRowComparer<BrokerClientInfo>.ByValue(static client => client.BytesSent);

    /// <summary>Gets the order of clients by the time of their connection.</summary>
    public static IComparer ClientConnected { get; } = LiveRowComparer<BrokerClientInfo>.ByValue(static client => client.ConnectedAt);

    /// <summary>Gets the order of clients by client identifier.</summary>
    public static IComparer ClientId { get; } = LiveRowComparer<BrokerClientInfo>.ByText(static client => client.ClientId);

    /// <summary>Gets the order of clients by the time of their latest packet.</summary>
    public static IComparer ClientLastPacket { get; } = LiveRowComparer<BrokerClientInfo>.ByValue(static client => client.LastPacketAt);

    /// <summary>Gets the order of clients by the messages received from them.</summary>
    public static IComparer ClientMessagesReceived { get; } = LiveRowComparer<BrokerClientInfo>.ByValue(static client => client.MessagesReceived);

    /// <summary>Gets the order of clients by the messages sent to them.</summary>
    public static IComparer ClientMessagesSent { get; } = LiveRowComparer<BrokerClientInfo>.ByValue(static client => client.MessagesSent);

    /// <summary>Gets the order of clients by MQTT version.</summary>
    public static IComparer ClientProtocol { get; } = LiveRowComparer<BrokerClientInfo>.ByText(static client => client.Protocol);

    /// <summary>Gets the order of clients by user name.</summary>
    public static IComparer ClientUser { get; } = LiveRowComparer<BrokerClientInfo>.ByText(static client => client.UserName);

    /// <summary>Gets the order of problems by client identifier.</summary>
    public static IComparer ProblemClient { get; } = LiveRowComparer<BrokerIncident>.ByText(static incident => incident.ClientId);

    /// <summary>Gets the order of problems by the number of occurrences.</summary>
    public static IComparer ProblemCount { get; } = LiveRowComparer<BrokerIncident>.ByValue(static incident => incident.Count);

    /// <summary>Gets the order of problems by detail.</summary>
    public static IComparer ProblemDetail { get; } = LiveRowComparer<BrokerIncident>.ByText(static incident => incident.Detail);

    /// <summary>Gets the order of problems by kind.</summary>
    public static IComparer ProblemKind { get; } = LiveRowComparer<BrokerIncident>.ByText(static incident => incident.Problem);

    /// <summary>Gets the order of problems by the time of their latest occurrence.</summary>
    public static IComparer ProblemTime { get; } = LiveRowComparer<BrokerIncident>.ByValue(static incident => incident.LastSeen);

    /// <summary>Gets the order of retained messages by payload.</summary>
    public static IComparer RetainedPayload { get; } = LiveRowComparer<BrokerRetainedMessageInfo>.ByText(static message => message.Payload);

    /// <summary>Gets the order of retained messages by quality of service.</summary>
    public static IComparer RetainedQualityOfService { get; } = LiveRowComparer<BrokerRetainedMessageInfo>.ByValue(static message => message.QualityOfService);

    /// <summary>Gets the order of retained messages by size.</summary>
    public static IComparer RetainedSize { get; } = LiveRowComparer<BrokerRetainedMessageInfo>.ByValue(static message => message.Size);

    /// <summary>Gets the order of retained messages by topic.</summary>
    public static IComparer RetainedTopic { get; } = LiveRowComparer<BrokerRetainedMessageInfo>.ByText(static message => message.Topic);

    /// <summary>Gets the order of sessions by client identifier.</summary>
    public static IComparer SessionClient { get; } = LiveRowComparer<BrokerSessionInfo>.ByText(static session => session.ClientId);

    /// <summary>Gets the order of sessions by the time of their creation.</summary>
    public static IComparer SessionCreated { get; } = LiveRowComparer<BrokerSessionInfo>.ByValue(static session => session.CreatedAt);

    /// <summary>Gets the order of sessions by expiry.</summary>
    public static IComparer SessionExpiry { get; } = LiveRowComparer<BrokerSessionInfo>.ByText(static session => session.Expiry);

    /// <summary>Gets the order of sessions by the number of waiting messages.</summary>
    public static IComparer SessionPending { get; } = LiveRowComparer<BrokerSessionInfo>.ByValue(static session => session.PendingMessages);

    /// <summary>Gets the order of sessions by state.</summary>
    public static IComparer SessionState { get; } = LiveRowComparer<BrokerSessionInfo>.ByText(static session => session.State);

    /// <summary>Gets the order of sessions by the number of subscriptions.</summary>
    public static IComparer SessionSubscriptions { get; } = LiveRowComparer<BrokerSessionInfo>.ByValue(static session => session.Subscriptions);

    /// <summary>Gets the order of subscriptions by client identifier.</summary>
    public static IComparer SubscriptionClient { get; } = LiveRowComparer<BrokerSubscriptionInfo>.ByText(static subscription => subscription.ClientId);

    /// <summary>Gets the order of subscriptions by topic filter.</summary>
    public static IComparer SubscriptionFilter { get; } = LiveRowComparer<BrokerSubscriptionInfo>.ByText(static subscription => subscription.TopicFilter);

    /// <summary>Gets the order of subscriptions by options.</summary>
    public static IComparer SubscriptionOptions { get; } = LiveRowComparer<BrokerSubscriptionInfo>.ByText(static subscription => subscription.Options);

    /// <summary>Gets the order of subscriptions by quality of service.</summary>
    public static IComparer SubscriptionQualityOfService { get; } = LiveRowComparer<BrokerSubscriptionInfo>.ByValue(static subscription => subscription.QualityOfService);
}
