// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Configuration;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows, publishes and saves dashboard tiles.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Stores the dashboard log source label.</summary>
    private const string DashboardSource = "Dashboard";

    /// <summary>The content type of plain tile values.</summary>
    private const string PlainTextType = "text/plain";

    /// <summary>Stores dashboard tiles keyed by exact MQTT topic.</summary>
    private readonly Dictionary<string, DashboardTileViewModel> _dashboardByTopic = [with(StringComparer.Ordinal)];

    /// <summary>Stores the dashboard layout file.</summary>
    private readonly DashboardLayoutStore _layoutStore = layoutStore;

    /// <summary>Stores the selected dashboard tile.</summary>
    [Reactive]
    private DashboardTileViewModel? _selectedDashboardTile;

    /// <summary>Gets dynamic dashboard tiles.</summary>
    public ObservableCollection<DashboardTileViewModel> DashboardTiles { get; } = [];

    /// <summary>Determines whether a topic identifies one value.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns><see langword="true"/> when the topic is not blank and contains no wildcard.</returns>
    private static bool IsConcreteTopic(string topic) =>
        !string.IsNullOrWhiteSpace(topic) && topic.AsSpan().IndexOfAny('#', '+') < 0;

    /// <summary>Adds a dashboard tile for a topic or selects the existing tile.</summary>
    /// <param name="topic">The exact MQTT topic represented by the tile.</param>
    /// <returns>The existing or newly created dashboard tile.</returns>
    private DashboardTileViewModel AddDashboardTile(string topic)
    {
        if (_dashboardByTopic.TryGetValue(topic, out var existing))
        {
            SelectedDashboardTile = existing;
            return existing;
        }

        var tile = new DashboardTileViewModel(topic, PublishTileAsync, RemoveDashboardTile, MoveDashboardTile);
        _dashboardByTopic.Add(topic, tile);
        DashboardTiles.Add(tile);
        SelectedDashboardTile = tile;
        return tile;
    }

    /// <summary>Adds a dashboard tile for the selected or manually entered topic.</summary>
    /// <returns>A task that completes when the dashboard tile has been added and subscribed.</returns>
    [ReactiveCommand]
    private Task AddSelectedTopicDashboardTile()
    {
        var selected = GetSelectedTopic();
        return AddTopicTileAsync(string.IsNullOrWhiteSpace(selected) ? Publisher.Topic : selected);
    }

    /// <summary>Adds a dashboard tile for a topic and subscribes to the topic.</summary>
    /// <param name="topic">The topic, which can be missing or contain wildcards.</param>
    /// <returns>A task that completes when the dashboard tile has been added and subscribed.</returns>
    [ReactiveCommand]
    private Task AddTopicTileAsync(string? topic)
    {
        if (topic is null || !IsConcreteTopic(topic))
        {
            Log.Add(ToolkitLogLevel.Warning, DashboardSource, "Select or enter a concrete topic before adding a dashboard tile.");
            return Task.CompletedTask;
        }

        _ = AddDashboardTile(topic);
        SaveDashboardLayout();
        if (!IsConnected)
        {
            return Task.CompletedTask;
        }

        var subscription = Subscription.ToRequest(topic);
        return Operations.RunAsync(
            "Subscribe dashboard",
            cancellationToken => _context.Session.SubscribeAsync(subscription, cancellationToken));
    }

    /// <summary>Loads the saved tiles.</summary>
    private void LoadDashboardLayout()
    {
        try
        {
            foreach (var layout in _layoutStore.Load())
            {
                if (IsConcreteTopic(layout.Topic))
                {
                    AddDashboardTile(layout.Topic).ApplyLayout(layout);
                }
            }
        }
        catch (Exception exception)
        {
            Log.Add(ToolkitLogLevel.Warning, DashboardSource, $"Dashboard layout was not loaded: {exception.Message}");
        }
    }

    /// <summary>Moves a dashboard tile by a signed offset.</summary>
    /// <param name="tile">The tile to move.</param>
    /// <param name="offset">The signed tile index offset.</param>
    private void MoveDashboardTile(DashboardTileViewModel tile, int offset)
    {
        var oldIndex = DashboardTiles.IndexOf(tile);
        var newIndex = oldIndex + offset;
        if (oldIndex < 0 || newIndex < 0 || newIndex >= DashboardTiles.Count)
        {
            return;
        }

        DashboardTiles.Move(oldIndex, newIndex);
        SaveDashboardLayout();
    }

    /// <summary>Publishes the editable value from a dashboard tile without changing the message in the Publish tab.</summary>
    /// <param name="tile">The tile to publish from.</param>
    /// <returns>A task that completes when the publish command has finished.</returns>
    private Task PublishTileAsync(DashboardTileViewModel tile)
    {
        var (format, contentType) = tile.VisualKind switch
        {
            DashboardVisualKind.Toggle => (PayloadFormat.Boolean, PlainTextType),
            DashboardVisualKind.Gauge => (PayloadFormat.Number, PlainTextType),
            DashboardVisualKind.Json => (PayloadFormat.Json, "application/json"),
            DashboardVisualKind.Binary => (PayloadFormat.Hex, "application/octet-stream"),
            _ => (PayloadFormat.Utf8Text, PlainTextType),
        };
        return PublishMessageAsync(new()
        {
            Topic = tile.Topic,
            Payload = tile.EditableValue,
            PayloadFormat = format,
            ContentType = contentType,
            PayloadFormatIndicator = tile.VisualKind == DashboardVisualKind.Binary
                ? MqttPayloadFormatIndicator.Unspecified
                : MqttPayloadFormatIndicator.CharacterData,
            Retain = tile.Retain,
            QualityOfService = tile.QualityOfService,
        });
    }

    /// <summary>Removes the tiles from the window without changing the saved layout.</summary>
    private void ReleaseDashboard()
    {
        _dashboardByTopic.Clear();
        DashboardTiles.Clear();
    }

    /// <summary>Removes a dashboard tile.</summary>
    /// <param name="tile">The tile to remove.</param>
    private void RemoveDashboardTile(DashboardTileViewModel tile)
    {
        _ = DashboardTiles.Remove(tile);
        _ = _dashboardByTopic.Remove(tile.Topic);
        if (ReferenceEquals(SelectedDashboardTile, tile))
        {
            SelectedDashboardTile = null;
        }

        SaveDashboardLayout();
    }

    /// <summary>Saves the dashboard layout to disk.</summary>
    [ReactiveCommand]
    private void SaveDashboardLayout()
    {
        var layouts = new DashboardTileLayout[DashboardTiles.Count];
        for (var index = 0; index < layouts.Length; index++)
        {
            layouts[index] = DashboardTiles[index].ToLayout();
        }

        try
        {
            _layoutStore.Save(layouts);
            Log.Add(ToolkitLogLevel.Info, DashboardSource, $"Saved {layouts.Length} dashboard tiles.");
        }
        catch (Exception exception)
        {
            Log.Add(ToolkitLogLevel.Error, DashboardSource, $"Dashboard layout was not saved: {exception.Message}");
        }
    }

    /// <summary>Updates any dashboard tile matching the received topic.</summary>
    /// <param name="message">The received MQTT message.</param>
    private void UpdateDashboard(ReceivedMqttMessage message)
    {
        if (_dashboardByTopic.TryGetValue(message.Topic, out var tile))
        {
            tile.Apply(message);
        }
    }
}
