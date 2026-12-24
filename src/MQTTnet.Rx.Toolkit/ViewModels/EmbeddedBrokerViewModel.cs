// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Configures, starts and monitors the embedded broker.</summary>
/// <param name="context">The shared Toolkit services.</param>
internal sealed partial class EmbeddedBrokerViewModel(ToolkitContext context) : ViewModelBase, IDisposable
{
    /// <summary>Stores why the latest start failed.</summary>
    [Reactive]
    private string? _failure;

    /// <summary>Gets the tables of the broker.</summary>
    public BrokerMonitorViewModel Monitor { get; } = new(context);

    /// <summary>Gets the settings for the next start.</summary>
    public BrokerSettingsViewModel Settings { get; } = new();

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Monitor.Dispose();

    /// <summary>Starts the broker and keeps the reason of a failure visible.</summary>
    /// <param name="options">The broker options.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The asynchronous operation.</returns>
    internal async Task StartAsync(EmbeddedBrokerOptions options, CancellationToken cancellationToken)
    {
        context.Ui.Post(() => Failure = null);
        try
        {
            await context.Session.StartEmbeddedServerAsync(options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            context.Ui.Post(() => Failure = $"The broker did not start: {exception.Message}");
            throw;
        }
    }
}
