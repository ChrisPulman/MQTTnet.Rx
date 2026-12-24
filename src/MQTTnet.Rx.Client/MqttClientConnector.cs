// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Connects raw MQTT clients, one attempt at a time for each client.</summary>
internal static class MqttClientConnector
{
    /// <summary>Holds the connection state of each client without extending its lifetime.</summary>
    private static readonly ConditionalWeakTable<IMqttClient, ConnectionState> States = [];

    /// <summary>Connects a client unless it is connected already.</summary>
    /// <param name="client">The client to connect.</param>
    /// <param name="options">The connection options.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>A task that completes when the client is connected.</returns>
    /// <exception cref="MqttClientConnectRejectedException">The broker refused the connection.</exception>
    /// <exception cref="MqttCommunicationTimedOutException">The broker did not answer within
    /// <see cref="MqttClientOptions.Timeout"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task EnsureConnectedAsync(
        IMqttClient client,
        MqttClientOptions options,
        CancellationToken cancellationToken) =>
        EnsureConnectedAsync(client, options, TimeProvider.System, cancellationToken);

    /// <summary>Connects a client unless it is connected already, using a time source for the timeout.</summary>
    /// <param name="client">The client to connect.</param>
    /// <param name="options">The connection options.</param>
    /// <param name="timeProvider">The time source.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>A task that completes when the client is connected.</returns>
    /// <exception cref="MqttClientConnectRejectedException">The broker refused the connection.</exception>
    /// <exception cref="MqttCommunicationTimedOutException">The broker did not answer within
    /// <see cref="MqttClientOptions.Timeout"/>.</exception>
    internal static async Task EnsureConnectedAsync(
        IMqttClient client,
        MqttClientOptions options,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        while (!client.IsConnected)
        {
            var attempt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var state = GetState(client);
            if (state.TryBegin(attempt.Task) is { } running)
            {
                await running.WaitAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            try
            {
                // Another attempt can have connected the client since the check above.
                if (!client.IsConnected)
                {
                    ThrowIfRefused(await ConnectAsync(client, options, timeProvider, cancellationToken).ConfigureAwait(false));
                }

                return;
            }
            finally
            {
                state.End();
                attempt.SetResult();
            }
        }
    }

    /// <summary>Connects a client again with its current options.</summary>
    /// <param name="client">The client to connect.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>A task that completes when the client is connected.</returns>
    /// <exception cref="InvalidOperationException">The client has no options because it was never connected.</exception>
    /// <exception cref="MqttClientConnectRejectedException">The broker refused the connection.</exception>
    /// <exception cref="MqttCommunicationTimedOutException">The broker did not answer within
    /// <see cref="MqttClientOptions.Timeout"/>.</exception>
    internal static Task ReconnectAsync(IMqttClient client, CancellationToken cancellationToken) =>
        client.Options is { } options
            ? ConnectOrThrowAsync(client, options, cancellationToken)
            : client.ReconnectAsync(cancellationToken);

    /// <summary>Makes one connection attempt and returns the answer of the broker.</summary>
    /// <param name="client">The client to connect.</param>
    /// <param name="options">The connection options.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The answer, which can be a refusal.</returns>
    /// <exception cref="MqttCommunicationTimedOutException">The broker did not answer within
    /// <see cref="MqttClientOptions.Timeout"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task<MqttClientConnectResult> ConnectAsync(
        IMqttClient client,
        MqttClientOptions options,
        CancellationToken cancellationToken) => ConnectAsync(client, options, TimeProvider.System, cancellationToken);

    /// <summary>Gets the number of unacknowledged messages the broker accepts from a client.</summary>
    /// <param name="client">The client to inspect.</param>
    /// <returns>The limit of the last connection, or 65535 when none is known.</returns>
    internal static int GetReceiveMaximum(IMqttClient client) =>
        States.TryGetValue(client, out var state) ? state.ReceiveMaximum : ushort.MaxValue;

    /// <summary>Gets the answer of the broker to the current or last connection of a client.</summary>
    /// <param name="client">The client to inspect.</param>
    /// <returns>The answer, or <see langword="null"/> when the client connects now or this class did not see how it
    /// connected.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static MqttClientConnectResult? GetConnectResult(IMqttClient client) =>
        States.TryGetValue(client, out var state) ? state.ConnectResult : null;

    /// <summary>Makes one connection attempt and returns the answer of the broker.</summary>
    /// <param name="client">The client to connect.</param>
    /// <param name="options">The connection options.</param>
    /// <param name="timeProvider">The time source.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The answer, which can be a refusal.</returns>
    /// <exception cref="MqttCommunicationTimedOutException">The broker did not answer within
    /// <see cref="MqttClientOptions.Timeout"/>.</exception>
    private static async Task<MqttClientConnectResult> ConnectAsync(
        IMqttClient client,
        MqttClientOptions options,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        _ = GetState(client);

        // MQTTnet applies the configured timeout only when the token it receives cannot be cancelled.
        using var timeout = new CancellationTokenSource(TimerLimits.Limit(options.Timeout), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        try
        {
            return await client.ConnectAsync(options, linked.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (linked.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new MqttCommunicationTimedOutException(exception);
        }
    }

    /// <summary>Gets the state of a client and starts to follow its connections.</summary>
    /// <param name="client">The client.</param>
    /// <returns>The state.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ConnectionState GetState(IMqttClient client) => States.GetValue(client, ConnectionState.Create);

    /// <summary>Makes one connection attempt and throws when the broker refuses it.</summary>
    /// <param name="client">The client to connect.</param>
    /// <param name="options">The connection options.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>A task that completes when the client is connected.</returns>
    /// <exception cref="MqttClientConnectRejectedException">The broker refused the connection.</exception>
    private static async Task ConnectOrThrowAsync(
        IMqttClient client,
        MqttClientOptions options,
        CancellationToken cancellationToken) =>
        ThrowIfRefused(await ConnectAsync(client, options, cancellationToken).ConfigureAwait(false));

    /// <summary>Throws when the broker refused a connection.</summary>
    /// <param name="result">The answer of the broker.</param>
    /// <exception cref="MqttClientConnectRejectedException">The broker refused the connection.</exception>
    private static void ThrowIfRefused(MqttClientConnectResult? result)
    {
        if (result is null || result.ResultCode == MqttClientConnectResultCode.Success)
        {
            return;
        }

        throw new MqttClientConnectRejectedException(result);
    }

    /// <summary>Holds what this class knows about the connection of one client.</summary>
    private sealed class ConnectionState
    {
        /// <summary>The attempt in progress.</summary>
        private Task? _attempt;

        /// <summary>Gets the number of unacknowledged messages the broker accepts.</summary>
        public int ReceiveMaximum
        {
            get => Volatile.Read(ref field);
            private set => Volatile.Write(ref field, value);
        } = ushort.MaxValue;

        /// <summary>Gets the answer of the broker to the current or last connection.</summary>
        public MqttClientConnectResult? ConnectResult
        {
            get => Volatile.Read(ref field);
            private set => Volatile.Write(ref field, value);
        }

        /// <summary>Creates the state of a client. The state does not keep the client alive.</summary>
        /// <param name="client">The client.</param>
        /// <returns>The state, which follows the connections of the client.</returns>
        public static ConnectionState Create(IMqttClient client)
        {
            _ = TopicAliasResolver.For(client);
            ServerKeepAlive.Follow(client);
            var state = new ConnectionState();
            client.ConnectingAsync += state.OnConnectingAsync;
            client.ConnectedAsync += state.OnConnectedAsync;
            return state;
        }

        /// <summary>Starts an attempt unless another one is in progress.</summary>
        /// <param name="attempt">A task that completes when the new attempt ends.</param>
        /// <returns>The attempt in progress, or <see langword="null"/> when the new one was started.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Task? TryBegin(Task attempt) => Interlocked.CompareExchange(ref _attempt, attempt, null);

        /// <summary>Ends the attempt in progress.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void End() => Volatile.Write(ref _attempt, null);

        /// <summary>Forgets the answer to the previous connection.</summary>
        /// <param name="args">The event data.</param>
        /// <returns>A completed task.</returns>
        private Task OnConnectingAsync(MqttClientConnectingEventArgs args)
        {
            ConnectResult = null;
            return Task.CompletedTask;
        }

        /// <summary>Records the answer to a new connection.</summary>
        /// <param name="args">The event data.</param>
        /// <returns>A completed task.</returns>
        private Task OnConnectedAsync(MqttClientConnectedEventArgs args)
        {
            // MQTTnet reports zero when the broker did not announce a limit, a value that MQTT itself forbids.
            var result = args.ConnectResult;
            ReceiveMaximum = result.ReceiveMaximum is { } limit and > 0 ? limit : ushort.MaxValue;
            ConnectResult = result;
            return Task.CompletedTask;
        }
    }
}
