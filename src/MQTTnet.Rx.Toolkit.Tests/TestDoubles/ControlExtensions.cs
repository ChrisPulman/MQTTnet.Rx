// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;

namespace MQTTnet.Rx.Toolkit.Tests.TestDoubles;

/// <summary>Finds and prepares controls of the workspace, whose areas have name scopes of their own.</summary>
internal static class ControlExtensions
{
    /// <summary>Searches the descendants of a control.</summary>
    /// <param name="root">The control to search.</param>
    extension(Control root)
    {
        /// <summary>Selects every tab that contains the control, so that it is part of the window.</summary>
        internal void Reveal()
        {
            List<TabItem> tabs = [];
            foreach (var ancestor in root.GetLogicalAncestors())
            {
                if (ancestor is TabItem tab)
                {
                    tabs.Insert(0, tab);
                }
            }

            foreach (var tab in tabs)
            {
                ((TabControl)tab.Parent!).SelectedItem = tab;
                Dispatcher.UIThread.RunJobs();
            }
        }

        /// <summary>Opens every expander, including nested ones.</summary>
        internal void ExpandAll()
        {
            foreach (var expander in root.FindAll<Expander>())
            {
                expander.IsExpanded = true;
            }

            Dispatcher.UIThread.RunJobs();
        }

        /// <summary>Opens a tab of the workspace.</summary>
        /// <param name="header">The tab name.</param>
        internal void OpenTab(string header)
        {
            foreach (var tab in root.FindAll<TabItem>())
            {
                tab.IsSelected |= header.Equals(tab.Header);
            }

            Dispatcher.UIThread.RunJobs();
        }

        /// <summary>Finds the descendants of a type.</summary>
        /// <typeparam name="T">The control type.</typeparam>
        /// <returns>The controls.</returns>
        internal IReadOnlyList<T> FindAll<T>()
            where T : Control
        {
            List<T> found = [];
            foreach (var element in root.GetLogicalDescendants())
            {
                if (element is T control)
                {
                    found.Add(control);
                }
            }

            return found;
        }

        /// <summary>Finds a descendant by its name.</summary>
        /// <typeparam name="T">The control type.</typeparam>
        /// <param name="name">The control name.</param>
        /// <returns>The control.</returns>
        /// <exception cref="InvalidOperationException">No control of this type has the name.</exception>
        internal T FindNamed<T>(string name)
            where T : Control
        {
            foreach (var control in root.FindAll<T>())
            {
                if (control.Name == name)
                {
                    return control;
                }
            }

            throw new InvalidOperationException($"The control {name} was not found.");
        }
    }
}
