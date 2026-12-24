// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Mitsubishi.Reactive;
#else
namespace MQTTnet.Rx.Mitsubishi;
#endif

/// <summary>Reports bridge failures to the caller or, without a callback, to the trace listeners.</summary>
internal static class MitsubishiBridgeDiagnostics
{
    /// <summary>Describes a failure of the MQTT client or message sequence.</summary>
    internal const string SourceFailure = "Mitsubishi MQTT subscription failed";

    /// <summary>Describes a payload that was not written to the PLC.</summary>
    internal const string WriteFailure = "Mitsubishi PLC write failed";

    /// <summary>Describes a tag value that was not published.</summary>
    internal const string PublishFailure = "Mitsubishi tag value could not be published";

    /// <summary>Reports one failure and keeps a throwing callback from reaching the bridge.</summary>
    /// <param name="onError">The error callback, or <see langword="null"/> to write to the trace listeners.</param>
    /// <param name="operation">Describes the failed operation.</param>
    /// <param name="error">The failure to report.</param>
    internal static void Report(Action<Exception>? onError, string operation, Exception error)
    {
        if (onError is null)
        {
            Trace.TraceError("{0}: {1}", operation, error);
            return;
        }

        try
        {
            onError(error);
        }
        catch (Exception callbackError)
        {
            Trace.TraceError("Mitsubishi bridge error callback failed: {0}", callbackError);
        }
    }
}
