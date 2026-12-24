// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Publishes messages.</summary>
internal sealed partial class MainWindowViewModel
{
    /// <summary>Stores the publish operation name.</summary>
    private const string PublishOperation = "Publish";

    /// <summary>Stores the editable MQTT publish message options.</summary>
    [Reactive]
    private PublishMessageViewModel _publisher = new();

    /// <summary>Adds an editable MQTT publish user property row.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [ReactiveCommand]
    private void AddPublishUserProperty() => Publisher.UserProperties.Add(new());

    /// <summary>Publishes the current message builder contents.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [ReactiveCommand]
    private Task PublishAsync() => PublishMessageAsync(Publisher);

    /// <summary>Validates and publishes a message with the metadata supported by the connection.</summary>
    /// <param name="message">The message to publish.</param>
    /// <returns>A task that completes when the operation has finished.</returns>
    private Task PublishMessageAsync(PublishMessageViewModel message)
    {
        var validation = message.Validate();
        if (validation.Length > 0)
        {
            Log.Add(ToolkitLogLevel.Error, PublishOperation, validation);
            return Task.CompletedTask;
        }

        var version = _context.Session.LastConnect?.Options.ProtocolVersion ?? Connection.ProtocolVersion;
        return Operations.RunAsync(
            PublishOperation,
            cancellationToken => _context.Session.PublishAsync(message.BuildMessage(version), cancellationToken));
    }

    /// <summary>Removes an MQTT publish user property row.</summary>
    /// <param name="property">The row to remove.</param>
    [ReactiveCommand]
    private void RemovePublishUserProperty(UserPropertyViewModel property) =>
        _ = Publisher.UserProperties.Remove(property);
}
