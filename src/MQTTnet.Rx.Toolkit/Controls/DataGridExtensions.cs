// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Keeps tables in order while the values of their rows change.</summary>
internal static class DataGridExtensions
{
    /// <summary>Extends a table.</summary>
    /// <param name="table">The table.</param>
    extension(DataGrid table)
    {
        /// <summary>Sorts the rows again when the user has chosen a sort column.</summary>
        internal void RestoreOrder()
        {
            if (table.CollectionView is { SortDescriptions.Count: > 0 } rows)
            {
                rows.Refresh();
            }
        }
    }
}
