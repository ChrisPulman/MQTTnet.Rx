// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
#if REACTIVE_SHIM
using MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
using MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Stores the queue of a resilient client in one JSON file.</summary>
/// <remarks>Every change of the queue replaces the whole file. A crash leaves either the old or the new queue. Give each
/// client its own file.</remarks>
[System.Diagnostics.DebuggerDisplay("FileResilientMqttClientStorage: {FilePath}")]
public sealed class FileResilientMqttClientStorage : IResilientMqttClientStorage
{
    /// <summary>Prevents overlapping file operations.</summary>
    private readonly Lock _gate = new();

    /// <summary>The path of the last file that could not be read.</summary>
    private volatile string? _unreadableFilePath;

    /// <summary>Initializes a new instance of the <see cref="FileResilientMqttClientStorage"/> class.</summary>
    /// <param name="filePath">The path of the file. The storage creates missing folders.</param>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is empty.</exception>
    public FileResilientMqttClientStorage(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = Path.GetFullPath(filePath);
    }

    /// <summary>Gets the full path of the file.</summary>
    public string FilePath { get; }

    /// <summary>Gets the path of the last file that could not be read, or <see langword="null"/> when there was none.</summary>
    /// <remarks>The storage renames such a file and starts with an empty queue.</remarks>
    public string? UnreadableFilePath => _unreadableFilePath;

    /// <summary>Reads the stored messages.</summary>
    /// <returns>The messages, oldest first. The list is empty when the file is missing or unreadable.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task<IList<ResilientMqttApplicationMessage>> LoadQueuedMessagesAsync() => Task.Run(Load);

    /// <summary>Replaces the stored messages.</summary>
    /// <param name="messages">The messages, oldest first.</param>
    /// <returns>A task that completes when the messages are written to the disk.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="messages"/> is <see langword="null"/>.</exception>
    public Task SaveQueuedMessagesAsync(IList<ResilientMqttApplicationMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var content = JsonSerializer.SerializeToUtf8Bytes(StoredMessageQueue.FromMessages(messages), QueueStorageJsonContext.Default.StoredMessageQueue);
        return Task.Run(() => Save(content));
    }

    /// <summary>Reads the file.</summary>
    /// <returns>The messages.</returns>
    private IList<ResilientMqttApplicationMessage> Load()
    {
        lock (_gate)
        {
            if (!File.Exists(FilePath))
            {
                return [];
            }

            try
            {
                var queue = JsonSerializer.Deserialize(File.ReadAllBytes(FilePath), QueueStorageJsonContext.Default.StoredMessageQueue);
                return queue is { IsSupported: true } ? queue.ToMessages() : SetAside();
            }
            catch (JsonException)
            {
                return SetAside();
            }
        }
    }

    /// <summary>Renames an unreadable file, so that the next save does not destroy it.</summary>
    /// <returns>An empty queue.</returns>
    private IList<ResilientMqttApplicationMessage> SetAside()
    {
        var unreadableFilePath = $"{FilePath}.unreadable-{Guid.NewGuid():N}";
        File.Move(FilePath, unreadableFilePath);
        _unreadableFilePath = unreadableFilePath;
        return [];
    }

    /// <summary>Writes a temporary file and then replaces the file with it.</summary>
    /// <param name="content">The new content.</param>
    private void Save(byte[] content)
    {
        lock (_gate)
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var temporaryFilePath = $"{FilePath}.tmp";
            using (var stream = new FileStream(temporaryFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(content);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryFilePath, FilePath, overwrite: true);
        }
    }
}
