// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Stores retained messages in one JSON file.</summary>
/// <remarks>
/// A save writes a temporary file and then replaces the previous file, so an interrupted save keeps the previous
/// messages. A file that is not valid JSON is renamed with the <c>.unreadable</c> extension and counts as empty.
/// </remarks>
[System.Diagnostics.DebuggerDisplay("FileMqttRetainedMessageStore: {FilePath}")]
public sealed class FileMqttRetainedMessageStore : IMqttRetainedMessageStore
{
    /// <summary>Initializes a new instance of the <see cref="FileMqttRetainedMessageStore"/> class.</summary>
    /// <param name="path">The path of the JSON file. Missing directories are created by the first save.</param>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    public FileMqttRetainedMessageStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        FilePath = Path.GetFullPath(path);
    }

    /// <summary>Gets the full path of the JSON file.</summary>
    public string FilePath { get; }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<MqttApplicationMessage>> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(FilePath))
        {
            return [];
        }

        try
        {
            return await ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            File.Move(FilePath, CreateUnreadableFilePath(), true);
            return [];
        }
    }

    /// <inheritdoc/>
    public async ValueTask SaveAsync(
        IReadOnlyList<MqttApplicationMessage> messages,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var models = new List<MqttRetainedMessageModel>(messages.Count);
        foreach (var message in messages)
        {
            models.Add(MqttRetainedMessageModel.Create(message));
        }

        _ = Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temporaryPath = $"{FilePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await WriteAsync(temporaryPath, models, cancellationToken).ConfigureAwait(false);
            File.Move(temporaryPath, FilePath, true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    /// <summary>Writes the models to a new file and forces them to the disk.</summary>
    /// <param name="path">The path of the new file.</param>
    /// <param name="models">The models to write.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the file is written.</returns>
    private static async Task WriteAsync(
        string path,
        List<MqttRetainedMessageModel> models,
        CancellationToken cancellationToken)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.Asynchronous | FileOptions.WriteThrough };
        await using var stream = new FileStream(path, options);
        await JsonSerializer
            .SerializeAsync(stream, models, MqttRetainedMessageJsonContext.Default.ListMqttRetainedMessageModel, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Reads the file.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The messages of the file that have a topic.</returns>
    /// <exception cref="JsonException">The file is not a valid list of retained messages.</exception>
    private async Task<IReadOnlyList<MqttApplicationMessage>> ReadAsync(CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(FilePath);
        var models = await JsonSerializer
            .DeserializeAsync(stream, MqttRetainedMessageJsonContext.Default.ListMqttRetainedMessageModel, cancellationToken)
            .ConfigureAwait(false) ?? [];
        var messages = new List<MqttApplicationMessage>(models.Count);
        foreach (var model in models)
        {
            if (model is { Topic.Length: > 0 })
            {
                messages.Add(model.ToApplicationMessage());
            }
        }

        return messages;
    }

    /// <summary>Creates the path that keeps an unreadable file.</summary>
    /// <returns>A path next to the file.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private string CreateUnreadableFilePath() =>
        $"{FilePath}.{Guid.CreateVersion7():N}.unreadable";
}
