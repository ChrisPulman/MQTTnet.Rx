// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using Avalonia.Controls;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Connects the message tables of different tabs with the selected message.</summary>
internal static class HistorySelectionExtensions
{
    /// <summary>Extends a message table.</summary>
    /// <param name="table">The table.</param>
    extension(DataGrid table)
    {
        /// <summary>
        /// Shows and changes the selected message while the table is visible. A hidden table must not be connected, because it selects another
        /// row on its own when the rows are replaced.
        /// </summary>
        internal void ShareSelectionWhileVisible()
        {
            MessageHistoryViewModel? history = null;
            table.AttachedToVisualTree += (_, _) =>
            {
                history = (table.DataContext as MainWindowViewModel)?.History;
                history?.PropertyChanged += OnHistoryChanged;
                table.SelectedItem = history?.Selected;
            };
            table.DetachedFromVisualTree += (_, _) =>
            {
                history?.PropertyChanged -= OnHistoryChanged;
                history = null;
            };
            table.SelectionChanged += (_, _) => history?.Selected = table.SelectedItem as StoredMessage;

            void OnHistoryChanged(object? _, PropertyChangedEventArgs change)
            {
                if (change.PropertyName == nameof(MessageHistoryViewModel.Selected))
                {
                    table.SelectedItem = history?.Selected;
                }
            }
        }
    }
}
