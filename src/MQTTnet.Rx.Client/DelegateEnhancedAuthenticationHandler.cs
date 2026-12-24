// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Runs a delegate for each AUTH packet of the broker.</summary>
/// <param name="handler">The delegate to run.</param>
internal sealed class DelegateEnhancedAuthenticationHandler(
    Func<MqttEnhancedAuthenticationEventArgs, CancellationToken, Task> handler) : IMqttEnhancedAuthenticationHandler
{
    /// <inheritdoc/>
    public Task HandleEnhancedAuthenticationAsync(MqttEnhancedAuthenticationEventArgs eventArgs)
    {
        ArgumentNullException.ThrowIfNull(eventArgs);
        return handler(eventArgs, eventArgs.CancellationToken);
    }
}
