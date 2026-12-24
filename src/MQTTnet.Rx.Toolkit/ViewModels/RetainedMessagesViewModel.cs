// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.Diagnostics;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Lists the retained messages of the configured broker.</summary>
internal sealed partial class RetainedMessagesViewModel : ViewModelBase, IDisposable
{
    /// <summary>Limits the number of listed messages.</summary>
    internal const int MaximumRows = 5000;

    /// <summary>The number of messages between two progress reports.</summary>
    private const int ProgressStep = 500;

    /// <summary>The shared Toolkit services.</summary>
    private readonly ToolkitContext _context;

    /// <summary>Protects the messages of the running scan.</summary>
    private readonly Lock _gate = new();

    /// <summary>Finds the current connection settings.</summary>
    private readonly Func<ConnectionOptionsViewModel> _getConnection;

    /// <summary>Receives every message.</summary>
    private readonly Action<DeviceMessage> _observe;

    /// <summary>Stores the messages in the order of their topics.</summary>
    [Reactive]
    private IReadOnlyList<RetainedMessage> _messages = [];

    /// <summary>Stores the selected message.</summary>
    [Reactive]
    private RetainedMessage? _selectedMessage;

    /// <summary>Stores the topic filter.</summary>
    [Reactive]
    private string _topicFilter = "#";

    /// <summary>Initializes a new instance of the <see cref="RetainedMessagesViewModel"/> class.</summary>
    /// <param name="context">The shared Toolkit services.</param>
    /// <param name="getConnection">Finds the current connection settings.</param>
    /// <param name="observe">Receives every message on a thread pool thread.</param>
    internal RetainedMessagesViewModel(ToolkitContext context, Func<ConnectionOptionsViewModel> getConnection, Action<DeviceMessage> observe)
    {
        _context = context;
        _getConnection = getConnection;
        _observe = observe;
        Job = new(context, "Retained message scan", "The scan uses a second connection to the configured broker and only reads.");
    }

    /// <summary>Gets the running scan.</summary>
    public BackgroundJob Job { get; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Job.Dispose();

    /// <summary>Describes the result.</summary>
    /// <param name="count">The number of messages.</param>
    /// <returns>The text.</returns>
    internal static string Describe(int count)
    {
        var text = string.Create(CultureInfo.CurrentCulture, $"Finished. Retained messages: {count}.");
        if (count > MaximumRows)
        {
            text += string.Create(CultureInfo.CurrentCulture, $" The list shows the first {MaximumRows}.");
        }

        return count < RetainedMessageScanner.MaximumMessages ? text : $"{text} The scan stopped at its limit. Use a narrower topic filter to see the others.";
    }

    /// <summary>Adds a message.</summary>
    /// <param name="rows">The list to extend.</param>
    /// <param name="message">The message.</param>
    internal void Add(List<RetainedMessage> rows, MqttApplicationMessage message)
    {
        var item = new DeviceMessage(message.Topic, message.Payload.ToArray(), true, _context.TimeProvider.GetLocalNow());
        _observe(item);
        int count;
        lock (_gate)
        {
            if (rows.Count >= MaximumRows)
            {
                return;
            }

            rows.Add(new(item.Topic, item.Payload.Length, message.QualityOfServiceLevel, DeviceMessage.Shorten(item.Text)));
            count = rows.Count;
        }

        if (count % ProgressStep != 0)
        {
            return;
        }

        _context.Ui.Post(() => Job.Status = string.Create(CultureInfo.CurrentCulture, $"Scanning. Retained messages: {count}."));
    }

    /// <summary>Cancels the scan.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Cancel() => Job.Cancel();

    /// <summary>Runs the scan.</summary>
    /// <returns>A task that completes when the scan has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ScanAsync() => Job.RunAsync(async cancellationToken =>
    {
        // The editors belong to the UI thread, so everything is read before the first await.
        var filter = TopicFilter.Trim();
        MqttTopicValidator.ThrowIfInvalidSubscribe(filter);
        var request = _getConnection().BuildConnectRequest();
        using var resources = request.Resources;
        request.Options.ClientId = TemporaryClient.CreateClientId();
        List<RetainedMessage> rows = [];
        var scanner = new RetainedMessageScanner(message => Add(rows, message), RetainedMessageScanner.MaximumMessages, _context.TimeProvider);
        var count = await scanner.RunAsync(request.Options, filter, cancellationToken).ConfigureAwait(false);
        List<RetainedMessage> sorted;
        lock (_gate)
        {
            sorted = [.. rows];
        }

        sorted.Sort(static (x, y) => string.CompareOrdinal(x.Topic, y.Topic));
        _context.Ui.Post(() => Messages = sorted);
        return Describe(count);
    });
}
