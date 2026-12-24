// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using TUnit.Assertions.Enums;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies a table whose list is read again and again.</summary>
public sealed class LiveTableTests
{
    /// <summary>Checks that rows stay in the table while their entry exists.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RowsStayWithTheirEntryAsync()
    {
        var table = new LiveTable<string>(static item => item[..1]);
        Show("b1", "d1");
        var first = table.Rows[0];
        var last = table.Rows[1];
        table.Selected = last;
        Show("a1", "b2", "c1", "d1");
        await AssertShownAsync("a1", "b2", "c1", "d1");
        await Assert.That(table.Rows[1]).IsSameReferenceAs(first);
        await Assert.That(table.Rows[^1]).IsSameReferenceAs(last);
        await Assert.That(table.Selected).IsSameReferenceAs(last);
        Show("d1", "b2");
        await AssertShownAsync("d1", "b2");
        await Assert.That(table.Rows[0]).IsSameReferenceAs(last);
        await Assert.That(table.Selected).IsSameReferenceAs(last);
        Show();
        await Assert.That(table.Rows).IsEmpty();
        await Assert.That(table.Selected).IsNull();
        Show("d2");
        await Assert.That(table.Rows[0]).IsNotSameReferenceAs(last);

        void Show(params string[] items) => table.Show(items, items.Length, string.Empty);

        async Task AssertShownAsync(params string[] expected) =>
            await Assert.That(Array.ConvertAll([.. table.Rows], static row => row.Data)).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    /// <summary>Checks that an unchanged entry causes no update of the window.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EqualEntryCausesNoChangeAsync()
    {
        const int total = 5;
        var table = new LiveTable<string>(static item => item[..1]);
        table.Show(["a1"], total, "note");
        using var changes = new Recording<string>();
        table.Rows[0].PropertyChanged += (_, change) => changes.Add(change.PropertyName!);
        table.Rows.CollectionChanged += (_, change) => changes.Add($"{change.Action}");
        table.Show([$"a{1}"], total, "note");
        await Assert.That(changes.Items).IsEmpty();
        table.Show(["a2"], total, "note");
        await Assert.That(changes.Items).IsEquivalentTo(new[] { nameof(LiveRow<>.Data) });
        await Assert.That((table.Count, table.Note)).IsEqualTo((total, "note"));
    }
}
