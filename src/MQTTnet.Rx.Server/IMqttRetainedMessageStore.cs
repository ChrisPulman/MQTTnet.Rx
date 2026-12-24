// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Stores the retained messages of a broker between two runs.</summary>
/// <remarks>
/// A broker loads the messages once before it starts. It then saves the complete current state after every change,
/// one call at a time, and skips states that were replaced while an earlier save was running.
/// </remarks>
public interface IMqttRetainedMessageStore
{
    /// <summary>Loads the stored messages.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The stored messages, or an empty list when nothing is stored.</returns>
    ValueTask<IReadOnlyList<MqttApplicationMessage>> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Replaces the stored messages.</summary>
    /// <param name="messages">Every message the broker retains.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A value task that completes when the messages are stored.</returns>
    ValueTask SaveAsync(IReadOnlyList<MqttApplicationMessage> messages, CancellationToken cancellationToken);
}
