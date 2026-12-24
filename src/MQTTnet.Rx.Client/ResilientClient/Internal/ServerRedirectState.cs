// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Diagnostics.PacketInspection;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Remembers the servers that a run should connect to after a redirect.</summary>
/// <param name="client">The MQTT client.</param>
/// <param name="logger">Receives failures of the redirect handler.</param>
internal sealed class ServerRedirectState(IMqttClient client, MqttNetSourceLogger logger)
{
    /// <summary>The options of the server that replaced the configured one.</summary>
    private MqttClientOptions? _permanentOptions;

    /// <summary>The options for the next attempt only.</summary>
    private MqttClientOptions? _nextOptions;

    /// <summary>The redirect that closed the last connection.</summary>
    private MqttServerRedirect? _closingRedirect;

    /// <summary>Starts a run without earlier redirects.</summary>
    /// <param name="options">The client options.</param>
    internal void Begin(ResilientMqttClientOptions options)
    {
        _permanentOptions = null;
        _nextOptions = null;
        Volatile.Write(ref _closingRedirect, null);
        if (options.ServerRedirectHandler is not null)
        {
            // The inspection copies every packet, so it is active only when it is needed.
            client.InspectPacketAsync += HandlePacketAsync;
        }
    }

    /// <summary>Ends the run.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void End() => client.InspectPacketAsync -= HandlePacketAsync;

    /// <summary>Applies the redirect of a refused connection.</summary>
    /// <param name="connectResult">The answer of the server, if any.</param>
    /// <param name="options">The client options.</param>
    /// <returns><see langword="true"/> when the next attempt uses another server.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryApplyRefusal(MqttClientConnectResult? connectResult, ResilientMqttClientOptions options) =>
        connectResult is not null && connectResult.TryGetServerRedirect(out var redirect) && TryApply(redirect, options);

    /// <summary>Gets the options for the next attempt.</summary>
    /// <param name="options">The client options.</param>
    /// <returns>The options of the server to connect to.</returns>
    internal MqttClientOptions GetClientOptions(ResilientMqttClientOptions options)
    {
        if (Interlocked.Exchange(ref _closingRedirect, null) is { } redirect)
        {
            _ = TryApply(redirect, options);
        }

        return _nextOptions ?? _permanentOptions ?? options.ClientOptions!;
    }

    /// <summary>Ends an attempt, so that a temporary redirect is used only once.</summary>
    internal void CompleteAttempt()
    {
        // The client takes the options only when an attempt starts. It rejects an attempt during a disconnection.
        if (ReferenceEquals(client.Options, _nextOptions))
        {
            _nextOptions = null;
        }
    }

    /// <summary>Remembers the redirect of a received DISCONNECT packet.</summary>
    /// <param name="args">The inspected packet.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task HandlePacketAsync(InspectMqttPacketEventArgs args)
    {
        if (ServerRedirectReader.TryRead(args, out var redirect))
        {
            Volatile.Write(ref _closingRedirect, redirect);
        }

        return Task.CompletedTask;
    }

    /// <summary>Asks the handler for the options of the other server.</summary>
    /// <param name="redirect">The redirect.</param>
    /// <param name="options">The client options.</param>
    /// <returns><see langword="true"/> when the handler accepted the redirect.</returns>
    private bool TryApply(MqttServerRedirect redirect, ResilientMqttClientOptions options)
    {
        MqttClientOptions? redirectedOptions = null;
        try
        {
            redirectedOptions = options.ServerRedirectHandler?.Invoke(redirect, _permanentOptions ?? options.ClientOptions!);
        }
        catch (Exception exception)
        {
            logger.Error(exception, "The server redirect handler failed.");
        }

        if (redirectedOptions is null)
        {
            return false;
        }

        logger.Info("Following the redirect to '{0}'.", redirect.ServerReference);
        if (redirect.IsPermanent)
        {
            _permanentOptions = redirectedOptions;
        }
        else
        {
            _nextOptions = redirectedOptions;
        }

        return true;
    }
}
