// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Threading;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Updates a view while it is visible, so that a hidden tab costs nothing.</summary>
internal static class VisibleRefreshExtensions
{
    /// <summary>Extends a view.</summary>
    /// <param name="view">The view.</param>
    extension(Control view)
    {
        /// <summary>Updates the view when it becomes visible, and then at a fixed interval until it is hidden.</summary>
        /// <typeparam name="T">The view model type.</typeparam>
        /// <param name="interval">The time between two updates.</param>
        /// <param name="refresh">Updates the view on the UI thread.</param>
        internal void RefreshWhileVisible<T>(TimeSpan interval, Action<T> refresh)
        {
            var timer = new DispatcherTimer { Interval = interval };
            timer.Tick += (_, _) => Refresh();
            view.AttachedToVisualTree += (_, _) =>
            {
                Refresh();
                timer.Start();
            };
            view.DetachedFromVisualTree += (_, _) => timer.Stop();

            void Refresh()
            {
                if (view.DataContext is T model)
                {
                    refresh(model);
                }
            }
        }
    }
}
