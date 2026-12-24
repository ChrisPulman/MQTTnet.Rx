// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows what the client requested for its connection and what the broker answered.</summary>
internal sealed partial class SessionViewModel : ViewModelBase, IDisposable
{
    /// <summary>Stores the event subscription.</summary>
    private readonly IDisposable _connection;

    /// <summary>Stores the state of the connection.</summary>
    [Reactive]
    private string _summary = string.Empty;

    /// <summary>Stores the compared settings.</summary>
    [Reactive]
    private IReadOnlyList<NegotiatedValue> _values = [];

    /// <summary>Initializes a new instance of the <see cref="SessionViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal SessionViewModel(ToolkitContext context)
    {
        Latency = new(context);
        _connection = context.Session.Connection.SubscribePrimitives(change =>
        {
            var attempt = context.Session.LastConnect;
            context.Ui.Post(() => Show(change.State, attempt));
        });
    }

    /// <summary>Gets the measurement of the time that the broker needs to answer.</summary>
    public LatencyViewModel Latency { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        Latency.Dispose();
        _connection.Dispose();
    }

    /// <summary>Describes a connection.</summary>
    /// <param name="state">The current state.</param>
    /// <param name="attempt">The latest answered connection request.</param>
    /// <param name="differences">The replaced and restricted settings.</param>
    /// <returns>The text.</returns>
    private static string Describe(ConnectionState state, ConnectAttempt attempt, string differences)
    {
        var time = attempt.Timestamp.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        if (attempt.Result.ResultCode != MqttClientConnectResultCode.Success)
        {
            return $"The broker refused the connection at {time}.";
        }

        if (state != ConnectionState.Connected)
        {
            return $"Not connected. The values belong to the connection that was opened at {time}.";
        }

        return differences.Length == 0
            ? $"Connected since {time}. The broker accepts every requested value."
            : $"Connected since {time}. The broker changes or limits the marked values.";
    }

    /// <summary>Shows a connection change.</summary>
    /// <param name="state">The current state.</param>
    /// <param name="attempt">The latest answered connection request, or null.</param>
    private void Show(ConnectionState state, ConnectAttempt? attempt)
    {
        if (attempt is null)
        {
            Summary = "Not connected. The values appear after the first connection.";
            return;
        }

        Values = NegotiatedSession.Compare(attempt);
        Summary = Describe(state, attempt, NegotiatedSession.DescribeDifferences(Values));
    }
}
