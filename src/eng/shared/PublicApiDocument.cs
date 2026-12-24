// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;

namespace MQTTnet.Rx.Engineering;

/// <summary>Writes the public API reference between two markers of a Markdown document.</summary>
internal static class PublicApiDocument
{
    /// <summary>Stores the line before the reference.</summary>
    private const string StartMarker = "<!-- PUBLIC_API_START -->";

    /// <summary>Stores the line after the reference.</summary>
    private const string EndMarker = "<!-- PUBLIC_API_END -->";

    /// <summary>Stores the documented libraries in the order of the document.</summary>
    private static readonly string[] Projects =
    [
        "MQTTnet.Rx.Client",
        "MQTTnet.Rx.Server",
        "MQTTnet.Rx.AspNetCore",
        "MQTTnet.Rx.Extensions.Rpc",
        "MQTTnet.Rx.Extensions.TopicTemplate",
        "MQTTnet.Rx.ABPlc",
        "MQTTnet.Rx.Mitsubishi",
        "MQTTnet.Rx.Modbus",
        "MQTTnet.Rx.OmronPlc",
        "MQTTnet.Rx.S7Plc",
        "MQTTnet.Rx.SerialPort",
        "MQTTnet.Rx.TwinCAT",
    ];

    /// <summary>Replaces the reference in a document.</summary>
    /// <param name="sourceDirectory">The directory that contains the project directories.</param>
    /// <param name="document">The Markdown file.</param>
    /// <param name="output">Receives the summary.</param>
    /// <returns>A task that completes when the document is written.</returns>
    /// <exception cref="ScriptException">Thrown when the document has no marker or a library cannot be read.</exception>
    internal static async Task UpdateAsync(string sourceDirectory, string document, TextWriter output)
    {
        if (!File.Exists(document))
        {
            throw new ScriptException($"The document '{document}' does not exist.");
        }

        var text = await File.ReadAllTextAsync(document).ConfigureAwait(false);
        var start = text.IndexOf(StartMarker, StringComparison.Ordinal);
        var end = text.IndexOf(EndMarker, StringComparison.Ordinal);
        if (start < 0 || end < start)
        {
            throw new ScriptException($"'{document}' does not contain '{StartMarker}' followed by '{EndMarker}'.");
        }

        var index = new StringBuilder();
        var body = new StringBuilder();
        var count = 0;
        foreach (var project in Projects)
        {
            var types = await PublicApiReader.ReadAsync(Path.Combine(sourceDirectory, project)).ConfigureAwait(false);
            count += types.Count;
            AppendIndex(index, project, types);
            AppendTypes(body, project, types);
        }

        var reference = $"""
            {StartMarker}

            <details>
            <summary>Type index ({count} exported types)</summary>

            {index}
            </details>

            {body}
            """;
        var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        await File.WriteAllTextAsync(document, text[..start] + reference.ReplaceLineEndings(newLine) + text[end..]).ConfigureAwait(false);
        await output.WriteLineAsync($"Documented {count} public types of {Projects.Length} libraries in '{document}'.").ConfigureAwait(false);
    }

    /// <summary>Writes the links to the types of one library.</summary>
    /// <param name="builder">Receives the text.</param>
    /// <param name="project">The library.</param>
    /// <param name="types">The types.</param>
    private static void AppendIndex(StringBuilder builder, string project, List<PublicApiType> types)
    {
        var separator = $"- **{project}:** ";
        foreach (var type in types)
        {
            _ = builder.Append(separator).Append("[`").Append(type.ShortName).Append("`](#").Append(type.Anchor).Append(')');
            separator = ", ";
        }

        _ = builder.Append('\n');
    }

    /// <summary>Writes the signatures of one library.</summary>
    /// <param name="builder">Receives the text.</param>
    /// <param name="project">The library.</param>
    /// <param name="types">The types.</param>
    private static void AppendTypes(StringBuilder builder, string project, List<PublicApiType> types)
    {
        var anchor = project.Replace(".", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        _ = builder.Append("<a id=\"").Append(anchor).Append("-api\"></a>\n### `").Append(project).Append("`\n\n");
        foreach (var type in types)
        {
            _ = builder.Append("<a id=\"").Append(type.Anchor).Append("\"></a>\n<details>\n<summary><code>")
                .Append(type.Name).Append("</code></summary>\n\n```text\n").Append(type.Declaration).Append('\n');
            foreach (var member in type.Members)
            {
                _ = builder.Append(member).Append('\n');
            }

            _ = builder.Append("```\n</details>\n\n");
        }
    }
}
