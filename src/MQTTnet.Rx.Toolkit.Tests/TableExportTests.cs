// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using Avalonia.Platform.Storage;
using MQTTnet.Rx.Toolkit.Controls;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using NSubstitute;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the export of tables.</summary>
public sealed class TableExportTests
{
    /// <summary>The title of the dialog.</summary>
    private const string Title = "Export";

    /// <summary>The suggested file name.</summary>
    private const string Name = "table";

    /// <summary>The exported table.</summary>
    private static readonly string?[][] Rows = [[nameof(Name), "Value"], ["a,b", "say \"hi\"\nagain"], [null, "=1+1"]];

    /// <summary>Checks that separators and quotes are written so that a spreadsheet reads the original values and runs no formula.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ValuesAreEscapedAsync()
    {
        await using var stream = new MemoryStream();
        await TableExport.WriteAsync(stream, Rows);
        var text = Encoding.UTF8.GetString(stream.ToArray());
        await Assert.That(text).IsEqualTo("\uFEFFName,Value\r\n\"a,b\",\"say \"\"hi\"\"\nagain\"\r\n,'=1+1\r\n");
    }

    /// <summary>Checks that the chosen file receives the table.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ChosenFileIsWrittenAsync()
    {
        using var storage = new FakeStorage();
        var written = await TableExport.SaveAsync(storage.Provider, Title, Name, Rows);
        await Assert.That(written).IsEqualTo(FakeStorage.FileName);
        await Assert.That(storage.Text).StartsWith("\uFEFFName,Value\r\n");
        await Assert.That(storage.Options!.SuggestedFileName).IsEqualTo(Name);
    }

    /// <summary>Checks that nothing is written when the user closes the dialog.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task CancelledDialogWritesNothingAsync()
    {
        using var storage = new FakeStorage { IsCancelled = true };
        await Assert.That(await TableExport.SaveAsync(storage.Provider, Title, Name, Rows)).IsNull();
        await Assert.That(storage.Text).IsEmpty();
    }

    /// <summary>Checks the error on systems without a file dialog.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingDialogIsReportedAsync()
    {
        var provider = Substitute.For<IStorageProvider>();
        await Assert.That(() => TableExport.SaveAsync(provider, Title, Name, Rows)).Throws<InvalidOperationException>();
    }
}
