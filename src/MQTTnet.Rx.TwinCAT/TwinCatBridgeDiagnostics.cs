// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Reports bridge failures to the caller or, without a callback, to the trace listeners.</summary>
internal static class TwinCatBridgeDiagnostics
{
    /// <summary>Describes a failure of the MQTT client or message sequence.</summary>
    internal const string SourceFailure = "TwinCAT MQTT subscription failed";

    /// <summary>Describes a payload that was not written to the PLC.</summary>
    internal const string WriteFailure = "TwinCAT write failed";

    /// <summary>Describes a value that was not published.</summary>
    internal const string PublishFailure = "TwinCAT value could not be published";

    /// <summary>Describes a failure of the ADS connection of an owned bridge.</summary>
    internal const string ConnectionFailure = "TwinCAT connection failed";

    /// <summary>Describes a failure of the callback that receives the linked structure.</summary>
    internal const string LinkedCallbackFailure = "TwinCAT structure callback failed";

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
            Trace.TraceError("TwinCAT bridge error callback failed: {0}", callbackError);
        }
    }

    /// <summary>Runs one step of a bridge and reports its failure, so that the bridge can continue.</summary>
    /// <param name="onError">The error callback, or <see langword="null"/> to write to the trace listeners.</param>
    /// <param name="operation">Describes the step.</param>
    /// <param name="step">The step to run.</param>
    internal static void Guard(Action<Exception>? onError, string operation, Action step)
    {
        try
        {
            step();
        }
        catch (Exception error)
        {
            Report(onError, operation, error);
        }
    }
}
