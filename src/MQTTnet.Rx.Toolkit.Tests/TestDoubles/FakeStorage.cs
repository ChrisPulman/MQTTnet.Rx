// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using Avalonia.Platform.Storage;
using NSubstitute;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>A file dialog that always chooses the same file in memory.</summary>
internal sealed class FakeStorage : IDisposable
{
    /// <summary>The name of the chosen file.</summary>
    internal const string FileName = "chosen.csv";

    /// <summary>Stores the written bytes.</summary>
    private readonly MemoryStream _content = new();

    /// <summary>Initializes a new instance of the <see cref="FakeStorage"/> class.</summary>
    internal FakeStorage()
    {
        var file = Substitute.For<IStorageFile>();
        _ = file.Name.Returns(FileName);
        _ = file.OpenWriteAsync().Returns(_content);
        _ = Provider.CanSave.Returns(true);
        _ = Provider.SaveFilePickerAsync(Arg.Do<FilePickerSaveOptions>(options => Options = options)).Returns(_ => IsCancelled ? null : file);
    }

    /// <summary>Gets or sets a value indicating whether the user closes the dialog without choosing a file.</summary>
    internal bool IsCancelled { get; set; }

    /// <summary>Gets the options of the last dialog.</summary>
    internal FilePickerSaveOptions? Options { get; private set; }

    /// <summary>Gets the dialog.</summary>
    internal IStorageProvider Provider { get; } = Substitute.For<IStorageProvider>();

    /// <summary>Gets the written text.</summary>
    internal string Text => Encoding.UTF8.GetString(_content.ToArray());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _content.Dispose();
}
