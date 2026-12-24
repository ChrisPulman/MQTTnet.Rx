// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Engineering;

/// <summary>Reports an expected script failure that needs a message rather than a stack trace.</summary>
public sealed class ScriptException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="ScriptException"/> class.</summary>
    public ScriptException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ScriptException"/> class.</summary>
    /// <param name="message">The failure shown to the caller.</param>
    public ScriptException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ScriptException"/> class.</summary>
    /// <param name="message">The failure shown to the caller.</param>
    /// <param name="innerException">The underlying failure.</param>
    public ScriptException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Runs a script body and converts expected failures into exit code 1.</summary>
    /// <param name="body">The script body.</param>
    /// <returns>The process exit code.</returns>
    internal static async Task<int> GuardAsync(Func<Task> body)
    {
        try
        {
            await body().ConfigureAwait(false);
            return 0;
        }
        catch (ScriptException exception)
        {
            await Console.Error.WriteLineAsync(exception.Message).ConfigureAwait(false);
            return 1;
        }
    }
}
