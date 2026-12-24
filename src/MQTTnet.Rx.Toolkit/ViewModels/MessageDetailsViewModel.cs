// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Media;
using MQTTnet.Rx.Toolkit.MessageHistory;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Shows the content of one message.</summary>
internal sealed partial class MessageDetailsViewModel : ViewModelBase
{
    /// <summary>Stores the shown message.</summary>
    private StoredMessage? _message;

    /// <summary>Stores the topic of the message.</summary>
    [Reactive]
    private string _title = string.Empty;

    /// <summary>Stores the most important properties.</summary>
    [Reactive]
    private string _summary = string.Empty;

    /// <summary>Stores the content of the selected view.</summary>
    [Reactive]
    private string _content = string.Empty;

    /// <summary>Stores the explanation of the selected view.</summary>
    [Reactive]
    private string _note = string.Empty;

    /// <summary>Stores whether a message is shown.</summary>
    [Reactive]
    private bool _hasMessage;

    /// <summary>Stores whether long lines are wrapped. The lines of the hex view stay complete.</summary>
    [Reactive]
    private TextWrapping _wrapping = TextWrapping.Wrap;

    /// <summary>Gets or sets the selected view. It stays selected when another message is shown.</summary>
    public Choice<MessageView> View
    {
        get => field ??= Views[0];
        set
        {
            _ = this.RaiseAndSetIfChanged(ref field, value);
            Show(_message);
        }
    }

    /// <summary>Gets the available views.</summary>
    public IReadOnlyList<Choice<MessageView>> Views { get; } =
    [
        new("Text", MessageView.Text),
        new("JSON", MessageView.Json),
        new("Hex", MessageView.Hex),
        new("Base64", MessageView.Base64),
        new("Properties", MessageView.Properties),
    ];

    /// <summary>Shows a message.</summary>
    /// <param name="message">The message, or null to show nothing.</param>
    internal void Show(StoredMessage? message)
    {
        _message = message;
        HasMessage = message is not null;
        var content = message is null ? new(string.Empty, string.Empty) : MessageContentFormatter.Format(message, View.Value.GetValueOrDefault());
        Title = message?.Message.Topic ?? string.Empty;
        Summary = message is null ? string.Empty : MessageProperties.Summarize(message);
        Wrapping = View.Value == MessageView.Hex ? TextWrapping.NoWrap : TextWrapping.Wrap;
        Content = content.Text;
        Note = content.Note;
    }
}
