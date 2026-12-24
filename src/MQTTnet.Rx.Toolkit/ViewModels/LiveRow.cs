// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Represents a table row whose content changes while its selection and its position stay.</summary>
/// <typeparam name="T">The content type.</typeparam>
/// <param name="key">The unique key.</param>
/// <param name="item">The content.</param>
internal sealed class LiveRow<T>(string key, T item) : ViewModelBase
{
    /// <summary>Gets or sets the content.</summary>
    public T Item
    {
        get;
        set => this.RaiseAndSetIfChanged(ref field, value);
    } = item;

    /// <summary>Gets the unique key.</summary>
    internal string Key { get; } = key;
}
