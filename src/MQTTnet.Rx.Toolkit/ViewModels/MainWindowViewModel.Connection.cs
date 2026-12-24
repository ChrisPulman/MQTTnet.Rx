// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Connects the client, runs the embedded broker and edits the connection rows.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Stores whether the embedded broker is running.</summary>
    [Reactive]
    private bool _isBrokerRunning;

    /// <summary>Stores the MQTT connection state.</summary>
    [Reactive]
    private bool _isConnected;

    /// <summary>Describes a connection change in the status bar.</summary>
    /// <param name="change">The connection change.</param>
    /// <returns>The status text.</returns>
    private static string DescribeConnection(ConnectionEvent change) => change.State switch
    {
        ConnectionState.Connected => "Connected",
        ConnectionState.Connecting => "Connecting",
        ConnectionState.Reconnecting => $"Reconnecting in {change.RetryDelay.GetValueOrDefault().TotalSeconds:0.#} s, attempt {change.Attempt}",
        _ => "Disconnected",
    };

    /// <summary>Adds an editable MQTT connection user property row.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [ReactiveCommand]
    private void AddConnectionUserProperty() => Connection.UserProperties.Add(new());

    /// <summary>Adds a scripted enhanced-authentication exchange step.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [ReactiveCommand]
    private void AddEnhancedAuthenticationStep() =>
        Connection.EnhancedAuthenticationSteps.Add(CreateEnhancedAuthenticationStep());

    /// <summary>Adds an editable MQTT will user property row.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [ReactiveCommand]
    private void AddWillUserProperty() => Connection.WillUserProperties.Add(new());

    /// <summary>Starts the embedded broker when requested, connects the client and requests the configured subscriptions.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ConnectAsync() => Operations.RunWithStatusAsync("Connect", async cancellationToken =>
    {
        // The editors belong to the UI thread, so everything is read before the first await.
        var broker = Connection.StartEmbeddedServer ? CreateBrokerOptions() : null;
        var subscriptions = CollectSubscriptions();
        WarnAboutIgnoredOptions();
        var request = Connection.BuildConnectRequest();
        try
        {
            if (broker is not null)
            {
                await EmbeddedBroker.StartAsync(broker, cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            request.Resources?.Dispose();
            throw;
        }

        await _context.Session.ConnectAsync(request, cancellationToken).ConfigureAwait(false);
        var failures = await SubscribeAllAsync(subscriptions, cancellationToken).ConfigureAwait(false);
        return failures switch
        {
            0 => "Connect complete",
            1 => "Connected, 1 subscription failed",
            _ => $"Connected, {failures} subscriptions failed",
        };
    });

    /// <summary>Creates the embedded broker options represented by the editors.</summary>
    /// <returns>The broker options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private EmbeddedBrokerOptions CreateBrokerOptions() => EmbeddedBroker.Settings.CreateOptions(Connection.EmbeddedServerPort);

    /// <summary>Creates the enhanced-authentication step represented by the current editor fields.</summary>
    /// <returns>The enhanced-authentication step.</returns>
    private EnhancedAuthenticationStepViewModel CreateEnhancedAuthenticationStep() =>
        new()
        {
            Data = Connection.EnhancedAuthenticationStepData,
            DataFormat = Connection.EnhancedAuthenticationStepDataFormat,
            Reason = Connection.EnhancedAuthenticationStepReason,
            ReasonCode = Connection.EnhancedAuthenticationStepReasonCode,
        };

    /// <summary>Disconnects the MQTT client and stops the embedded broker.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task DisconnectAsync() => Operations.RunAsync("Disconnect", async cancellationToken =>
    {
        try
        {
            await _context.Session.DisconnectAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await _context.Session.StopEmbeddedServerAsync(cancellationToken).ConfigureAwait(false);
        }
    });

    /// <summary>Removes an MQTT connection user property row.</summary>
    /// <param name="property">The row to remove.</param>
    [ReactiveCommand]
    private void RemoveConnectionUserProperty(UserPropertyViewModel property) =>
        _ = Connection.UserProperties.Remove(property);

    /// <summary>Removes a scripted enhanced-authentication exchange step.</summary>
    /// <param name="step">The step to remove.</param>
    [ReactiveCommand]
    private void RemoveEnhancedAuthenticationStep(EnhancedAuthenticationStepViewModel step) =>
        _ = Connection.EnhancedAuthenticationSteps.Remove(step);

    /// <summary>Removes an MQTT will user property row.</summary>
    /// <param name="property">The row to remove.</param>
    [ReactiveCommand]
    private void RemoveWillUserProperty(UserPropertyViewModel property) =>
        _ = Connection.WillUserProperties.Remove(property);

    /// <summary>Sends an enhanced-authentication step during an active exchange.</summary>
    /// <returns>A task representing the asynchronous send operation.</returns>
    [ReactiveCommand]
    private Task SendEnhancedAuthenticationExchange()
    {
        var step = CreateEnhancedAuthenticationStep();
        return Operations.RunAsync(
            "Send enhanced authentication",
            cancellationToken => _context.Session.SendEnhancedAuthenticationExchangeDataAsync(step, cancellationToken));
    }

    /// <summary>Shows a connection change.</summary>
    /// <param name="change">The connection change.</param>
    private void ShowConnection(ConnectionEvent change)
    {
        IsConnected = change.State == ConnectionState.Connected;
        Operations.Status = DescribeConnection(change);
    }

    /// <summary>Starts the embedded broker without connecting the client.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task StartBrokerAsync() => Operations.RunAsync(
        "Start broker",
        cancellationToken => EmbeddedBroker.StartAsync(CreateBrokerOptions(), cancellationToken));

    /// <summary>Stops the embedded broker without changing the client connection to another broker.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task StopBrokerAsync() => Operations.RunAsync("Stop broker", _context.Session.StopEmbeddedServerAsync);

    /// <summary>Logs the entered values that the selected MQTT version cannot send.</summary>
    private void WarnAboutIgnoredOptions()
    {
        var ignored = Connection.GetIgnoredOptions();
        if (ignored.Count > 0)
        {
            Log.Add(ToolkitLogLevel.Warning, "Connect", $"These options have no effect with the selected MQTT version or transport: {string.Join(", ", ignored)}.");
        }
    }
}
