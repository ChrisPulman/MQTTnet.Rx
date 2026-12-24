// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Edits a list of MQTT 5 user properties.</summary>
internal sealed partial class UserPropertiesEditor : UserControl
{
    /// <summary>Identifies the <see cref="ItemsSource"/> property.</summary>
    public static readonly StyledProperty<IEnumerable<UserPropertyViewModel>?> ItemsSourceProperty =
        AvaloniaProperty.Register<UserPropertiesEditor, IEnumerable<UserPropertyViewModel>?>(nameof(ItemsSource));

    /// <summary>Identifies the <see cref="AddCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> AddCommandProperty =
        AvaloniaProperty.Register<UserPropertiesEditor, ICommand?>(nameof(AddCommand));

    /// <summary>Identifies the <see cref="RemoveCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> RemoveCommandProperty =
        AvaloniaProperty.Register<UserPropertiesEditor, ICommand?>(nameof(RemoveCommand));

    /// <summary>Initializes a new instance of the <see cref="UserPropertiesEditor"/> class.</summary>
    public UserPropertiesEditor() => InitializeComponent();

    /// <summary>Gets or sets the edited properties.</summary>
    public IEnumerable<UserPropertyViewModel>? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>Gets or sets the command that adds an empty property.</summary>
    public ICommand? AddCommand
    {
        get => GetValue(AddCommandProperty);
        set => SetValue(AddCommandProperty, value);
    }

    /// <summary>Gets or sets the command that removes the property passed as its parameter.</summary>
    public ICommand? RemoveCommand
    {
        get => GetValue(RemoveCommandProperty);
        set => SetValue(RemoveCommandProperty, value);
    }
}
