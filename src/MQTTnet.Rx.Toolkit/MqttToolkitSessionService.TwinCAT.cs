// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if WINDOWS
using IoT.Driver.TwinCATRx;
#endif
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.ViewModels;
#if WINDOWS
using MQTTnet.Rx.TwinCAT;
using ReactiveUI.Primitives.Signals;
#endif

namespace MQTTnet.Rx.Toolkit;

/// <summary>Coordinates PLC structure publication with the MQTT connection lifecycle.</summary>
internal sealed partial class MqttToolkitSessionService
{
#if WINDOWS
    /// <summary>Stores the log source used for structure bridge events.</summary>
    private const string TwinCatSource = "TwinCAT";

    /// <summary>Stores the active structure publication and its owned ADS connection.</summary>
    private IDisposable? _twinCatBridge;

    /// <summary>Gets or sets the ADS factory used by the structure bridge.</summary>
    internal Func<IRxTcAdsClient> TwinCatClientFactory { get; set; } = static () => new RxTcAdsClient();
#endif

    /// <inheritdoc/>
    public Task StartTwinCatBridgeAsync(TwinCatBridgeViewModel configuration, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
#if WINDOWS
        return RunLifecycleAsync(
            _ =>
            {
                StartTwinCatBridgeCore(configuration);
                return Task.CompletedTask;
            },
            cancellationToken);
#else
        return RunLifecycleAsync(
            static _ => throw new PlatformNotSupportedException("TwinCAT ADS requires the Windows Toolkit build."),
            cancellationToken);
#endif
    }

    /// <inheritdoc/>
    public Task StopTwinCatBridgeAsync(CancellationToken cancellationToken)
    {
#if WINDOWS
        return RunLifecycleAsync(
            _ =>
            {
                StopTwinCatBridgeCore();
                return Task.CompletedTask;
            },
            cancellationToken);
#else
        // The portable build cannot start a bridge.
        return RunLifecycleAsync(static _ => Task.CompletedTask, cancellationToken);
#endif
    }

#if WINDOWS
    /// <summary>Starts the bridge while the caller owns the session lifecycle gate.</summary>
    /// <param name="configuration">The structure configuration.</param>
    /// <exception cref="InvalidOperationException">The client is not connected.</exception>
    private void StartTwinCatBridgeCore(TwinCatBridgeViewModel configuration)
    {
        var client = RequireConnection().Client;
        if (!client.IsConnected)
        {
            throw new InvalidOperationException("Connect to the MQTT broker before subscribing to a PLC structure.");
        }

        var options = configuration.BuildOptions();
        options.ErrorHandler = exception => _outputs.Write(ToolkitLogLevel.Error, TwinCatSource, exception.Message, exception);
        options.StructureLinked = _ => _outputs.Write(ToolkitLogLevel.Info, TwinCatSource, $"Structure {options.PlcVariable} linked; publishing members under {options.TopicPrefix}.");
        StopTwinCatBridgeCore();
        _twinCatBridge = Signal.Emit(client).PublishTcStructure(options, TwinCatClientFactory);
        _outputs.Write(ToolkitLogLevel.Info, TwinCatSource, "Structure subscription started. Waiting for ADS data; connection progress and errors appear in this log.");
    }

    /// <summary>Stops the bridge while the caller owns the session lifecycle gate.</summary>
    private void StopTwinCatBridgeCore()
    {
        var bridge = _twinCatBridge;
        _twinCatBridge = null;
        bridge?.Dispose();
        if (bridge is null)
        {
            return;
        }

        _outputs.Write(ToolkitLogLevel.Info, TwinCatSource, "Structure subscription stopped.");
    }
#endif
}
