// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Channels;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Serializes asynchronous server lifecycle operations.</summary>
internal sealed class LifecycleGate
{
    /// <summary>Stores the single token that grants access to the lifecycle gate.</summary>
    private readonly Channel<byte> _tokens = System.Threading.Channels.Channel.CreateBounded<byte>(1);

    /// <summary>Initializes a new instance of the <see cref="LifecycleGate"/> class.</summary>
    internal LifecycleGate() => _ = _tokens.Writer.TryWrite(0);

    /// <summary>Enters the gate.</summary>
    /// <param name="cancellationToken">Cancels the wait to enter the gate.</param>
    /// <returns>A value task that completes after entering the gate.</returns>
    internal async ValueTask EnterAsync(CancellationToken cancellationToken) =>
        _ = await _tokens.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>Exits the gate.</summary>
    internal void Exit() => _ = _tokens.Writer.TryWrite(0);
}
