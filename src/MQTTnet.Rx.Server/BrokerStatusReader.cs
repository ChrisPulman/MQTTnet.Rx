// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Reads the status of a broker that can stop at any time.</summary>
internal static class BrokerStatusReader
{
    /// <summary>Reads the connected clients.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>The connected clients, or an empty list when the broker is stopped.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task<IList<MqttClientStatus>> ReadClientsAsync(MqttServer server) =>
        ReadAsync(server, static value => value.GetClientsAsync());

    /// <summary>Reads the sessions, including the sessions of disconnected clients.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>The sessions, or an empty list when the broker is stopped.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task<IList<MqttSessionStatus>> ReadSessionsAsync(MqttServer server) =>
        ReadAsync(server, static value => value.GetSessionsAsync());

    /// <summary>Reads the present session of a client.</summary>
    /// <param name="server">The broker.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <returns>The session, or <see langword="null"/> when the client has none or the broker is stopped.</returns>
    internal static async Task<MqttSessionStatus?> ReadSessionAsync(MqttServer server, string clientId)
    {
        try
        {
            return await server.GetSessionAsync(clientId).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Reads the retained messages.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>The retained messages, or an empty list when the broker is stopped.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task<IList<MqttApplicationMessage>> ReadRetainedMessagesAsync(MqttServer server) =>
        ReadAsync(server, static value => value.GetRetainedMessagesAsync());

    /// <summary>Reads the load of the broker.</summary>
    /// <param name="server">The broker.</param>
    /// <returns>The load. Every count is zero when the broker is stopped.</returns>
    internal static async Task<MqttServerStatistics> ReadStatisticsAsync(MqttServer server)
    {
        var clients = await ReadClientsAsync(server).ConfigureAwait(false);
        var sessions = await ReadSessionsAsync(server).ConfigureAwait(false);
        var retained = await ReadRetainedMessagesAsync(server).ConfigureAwait(false);
        var statistics = new MqttServerStatistics(
            server.IsStarted,
            clients.Count,
            sessions.Count,
            retained.Count,
            0,
            0,
            0,
            0,
            0,
            0,
            0);
        foreach (var client in clients)
        {
            statistics = Add(statistics, client);
        }

        var pending = 0L;
        foreach (var session in sessions)
        {
            pending += session.PendingApplicationMessagesCount;
        }

        return statistics with { PendingApplicationMessagesCount = pending };
    }

    /// <summary>Adds the transfer counts of one client.</summary>
    /// <param name="statistics">The load so far.</param>
    /// <param name="client">The client.</param>
    /// <returns>The load including the client.</returns>
    /// <remarks>
    /// MQTTnet counts bytes from the view of the broker, but packets and messages from the view of the client.
    /// </remarks>
    private static MqttServerStatistics Add(MqttServerStatistics statistics, MqttClientStatus client) =>
        statistics with
        {
            BytesReceived = statistics.BytesReceived + client.BytesReceived,
            BytesSent = statistics.BytesSent + client.BytesSent,
            ReceivedPacketsCount = statistics.ReceivedPacketsCount + client.SentPacketsCount,
            SentPacketsCount = statistics.SentPacketsCount + client.ReceivedPacketsCount,
            ReceivedApplicationMessagesCount =
                statistics.ReceivedApplicationMessagesCount + client.SentApplicationMessagesCount,
            SentApplicationMessagesCount = statistics.SentApplicationMessagesCount + client.ReceivedApplicationMessagesCount,
        };

    /// <summary>Runs one query.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="server">The broker.</param>
    /// <param name="query">The query.</param>
    /// <returns>The result, or an empty list when the broker is stopped.</returns>
    private static async Task<IList<T>> ReadAsync<T>(MqttServer server, Func<MqttServer, Task<IList<T>>> query)
    {
        try
        {
            return await query(server).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            return [];
        }
    }
}
