// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Devices;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows the devices that describe themselves in the received messages.</summary>
internal sealed partial class DevicesViewModel : ViewModelBase, IDisposable
{
    /// <summary>The shortest time between two updates of the tables.</summary>
    internal static readonly TimeSpan UpdateInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Stores the rows of the devices.</summary>
    private readonly KeyedRows<DeviceInfo> _devices = new();

    /// <summary>Stores the rows of the values of the selected device.</summary>
    private readonly KeyedRows<DeviceEntity> _entities = new();

    /// <summary>Recognizes devices.</summary>
    private readonly DeviceRegistry _registry = new();

    /// <summary>Starts the next update.</summary>
    private readonly ITimer _timer;

    /// <summary>Tracks whether an update has been requested.</summary>
    private int _isUpdateRequested;

    /// <summary>Stores the row of the selected device.</summary>
    private LiveRow<DeviceInfo>? _selectedDevice;

    /// <summary>Stores the row of the selected value.</summary>
    [Reactive]
    private LiveRow<DeviceEntity>? _selectedEntity;

    /// <summary>Stores the number of devices.</summary>
    [Reactive]
    private string _summary = "No devices yet. Subscribe to their topics, or scan the retained messages of the broker.";

    /// <summary>Initializes a new instance of the <see cref="DevicesViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    internal DevicesViewModel(ToolkitContext context) =>
        _timer = context.TimeProvider.CreateTimer(_ => context.Ui.Post(Update), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

    /// <summary>Gets the devices.</summary>
    public ObservableCollection<LiveRow<DeviceInfo>> Devices => _devices.Rows;

    /// <summary>Gets the values of the selected device.</summary>
    public ObservableCollection<LiveRow<DeviceEntity>> Entities => _entities.Rows;

    /// <summary>Gets or sets the row of the selected device.</summary>
    public LiveRow<DeviceInfo>? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (_selectedDevice == value)
            {
                return;
            }

            _ = this.RaiseAndSetIfChanged(ref _selectedDevice, value);
            _entities.Clear();
            ShowEntities();
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _timer.Dispose();

    /// <summary>Examines a message. This method can be called from any thread.</summary>
    /// <param name="message">The message.</param>
    internal void Observe(DeviceMessage message)
    {
        if (_registry.Read(message) && Interlocked.Exchange(ref _isUpdateRequested, 1) == 0)
        {
            _ = _timer.Change(UpdateInterval, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Removes all devices.</summary>
    [ReactiveCommand]
    private void Clear()
    {
        _registry.Clear();
        SelectedDevice = null;
        _devices.Clear();
        Update();
    }

    /// <summary>Shows the values of the selected device.</summary>
    private void ShowEntities()
    {
        if (SelectedDevice is not { } device)
        {
            return;
        }

        HashSet<string> keys = [with(StringComparer.Ordinal)];
        foreach (var entity in _registry.GetEntities(device.Key))
        {
            _ = keys.Add(entity.Id);
            _entities.Set(entity.Id, entity);
        }

        _entities.RemoveOthers(keys);
    }

    /// <summary>Shows the changes since the last update.</summary>
    private void Update()
    {
        Volatile.Write(ref _isUpdateRequested, 0);
        var changes = _registry.TakeChanges();
        foreach (var (key, device) in changes.Devices)
        {
            if (device is null)
            {
                _devices.Remove(key);
            }
            else
            {
                _devices.Set(key, device);
            }
        }

        if (SelectedDevice is { } selected && changes.Devices.ContainsKey(selected.Key))
        {
            ShowEntities();
        }

        Summary = string.Create(CultureInfo.CurrentCulture, $"Devices: {changes.DeviceCount}.");
        if (changes.DroppedCount != 0)
        {
            Summary += string.Create(
                CultureInfo.CurrentCulture,
                $" Not shown: {changes.DroppedCount} devices or values, because the limit of {DeviceStore.MaximumDevices} devices or {Device.MaximumEntities} values of a device is reached.");
        }
    }
}
