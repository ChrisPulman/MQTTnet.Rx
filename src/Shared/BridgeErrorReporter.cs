// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Bridges.Reactive;
#else
namespace MQTTnet.Rx.Bridges;
#endif

/// <summary>Reports device bridge failures so that one failed message does not end a bridge.</summary>
/// <param name="onError">Receives each failure, or <see langword="null"/> to write failures to <see cref="Trace"/>.</param>
internal sealed class BridgeErrorReporter(Action<Exception>? onError)
{
    /// <summary>Reports one failure.</summary>
    /// <param name="error">The failure to report.</param>
    internal void Report(Exception error)
    {
        if (onError is null)
        {
            Trace.TraceError(error.ToString());
            return;
        }

        try
        {
            onError(error);
        }
        catch (Exception callbackError)
        {
            Trace.TraceError(callbackError.ToString());
        }
    }
}
