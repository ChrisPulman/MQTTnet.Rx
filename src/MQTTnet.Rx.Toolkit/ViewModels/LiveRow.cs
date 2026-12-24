// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>A table row whose values change while its place and its selection stay.</summary>
/// <typeparam name="T">The type of the values, which must compare by value.</typeparam>
/// <param name="key">The text that identifies the row.</param>
/// <param name="data">The first values.</param>
internal sealed partial class LiveRow<T>(string key, T data) : ViewModelBase
    where T : class
{
    /// <summary>Stores the current values.</summary>
    [Reactive]
    private T _data = data;

    /// <summary>Gets the text that identifies the row.</summary>
    internal string Key { get; } = key;
}
