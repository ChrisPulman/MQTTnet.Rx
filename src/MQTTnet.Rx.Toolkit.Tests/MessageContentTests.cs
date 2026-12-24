// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.MessageHistory;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies how the content of a message is shown.</summary>
public sealed class MessageContentTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The largest length of a preview including its mark.</summary>
    private const int PreviewLength = PayloadPreview.MaximumLength + 1;

    /// <summary>Checks that a preview is one line and that a long payload is marked.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PreviewIsShortLineAsync()
    {
        await Assert.That(PayloadPreview.Create("a\r\nb")).IsEqualTo("a  b");
        await Assert.That(PayloadPreview.Create(string.Empty)).IsEmpty();
        var text = new string('x', PayloadPreview.MaximumLength);
        await Assert.That(PayloadPreview.Create(text)).IsEqualTo(text);
        await Assert.That(PayloadPreview.Create($"{text}y")).IsEqualTo($"{text}…");
        var withSymbol = PayloadPreview.Create($"{text[1..]}😀");
        await Assert.That(withSymbol).IsEqualTo($"{text[1..]}…");
        await Assert.That(withSymbol).Length().IsEqualTo(PreviewLength - 1);
    }

    /// <summary>Checks the text, JSON, hexadecimal and base64 view of a JSON payload.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ViewsShowJsonPayloadAsync()
    {
        var message = MessageSamples.Store(Topic, "{\"unit\":\"°C\",\"value\":21}");
        await Assert.That(MessageContentFormatter.Format(message, MessageView.Text)).IsEqualTo(new("{\"unit\":\"°C\",\"value\":21}", string.Empty));
        await Assert.That(MessageContentFormatter.Format(message, MessageView.Json).Text.ReplaceLineEndings("\n")).IsEqualTo("{\n  \"unit\": \"°C\",\n  \"value\": 21\n}");
        var hex = MessageContentFormatter.Format(message, MessageView.Hex);
        await Assert.That(hex.Text).IsEqualTo(
            "000000  7B 22 75 6E 69 74 22 3A 22 C2 B0 43 22 2C 22 76  {\"unit\":\"..C\",\"v\n"
            + "000010  61 6C 75 65 22 3A 32 31 7D                       alue\":21}\n");
        await Assert.That(MessageContentFormatter.Format(message, MessageView.Base64).Text).IsEqualTo(message.Message.RawPayloadBase64);
    }

    /// <summary>Checks the explanations for payloads that a view cannot show as expected.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ViewsExplainOtherPayloadsAsync()
    {
        var text = MessageSamples.Store(Topic, "{\"value\":");
        var json = MessageContentFormatter.Format(text, MessageView.Json);
        await Assert.That(json.Text).IsEqualTo("{\"value\":");
        await Assert.That(json.Note).StartsWith("The payload is not valid JSON");
        var binary = new StoredMessage(1, MessageSamples.FromClient(MessageSamples.Create(Topic, [0xFF, 0x00], static _ => { })));
        await Assert.That(MessageContentFormatter.Format(binary, MessageView.Text)).IsEqualTo(
            new("FF00", "The payload is not text. Its bytes are shown as hexadecimal digits."));
        await Assert.That(MessageContentFormatter.Format(MessageSamples.Store(Topic, string.Empty), MessageView.Hex)).IsEqualTo(new(string.Empty, "The payload is empty."));
        var large = MessageSamples.Store(Topic, new('x', MessageContentFormatter.MaximumLength + 1));
        var shortened = MessageContentFormatter.Format(large, MessageView.Text);
        await Assert.That(shortened.Text).Length().IsEqualTo(MessageContentFormatter.MaximumLength);
        await Assert.That(shortened.Note).StartsWith("Only the first");
        await Assert.That(MessageContentFormatter.Format(large, MessageView.Hex).Note).Contains("bytes are shown");
    }

    /// <summary>Checks that the properties are listed and that secrets are masked.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PropertiesHideSecretsAsync()
    {
        var full = new StoredMessage(1, MessageSamples.FromBroker(MessageSamples.CreateComplete(Topic, "1"u8.ToArray())));
        var text = MessageContentFormatter.Format(full, MessageView.Properties).Text;
        await Assert.That(text).Contains("Embedded broker");
        await Assert.That(text).Contains("press-7");
        await Assert.That(text).Contains("Payload                    1 byte, Number");
        await Assert.That(text).Contains("Expires after (s)          90");
        await Assert.That(text).Contains("User property site         north");
        await Assert.That(text).Contains($"User property X-Access-Token {SecretMask.Mask}");
        await Assert.That(text).DoesNotContain(MessageSamples.Secret);
        await Assert.That(text).DoesNotContain("operator");
        await Assert.That(MessageProperties.Summarize(full)).IsEqualTo("2026-01-01 00:00:00.000  |  QoS 2  |  1 byte, Number  |  Retained  |  From press-7");
        var simple = MessageSamples.Store(Topic, "42");
        text = MessageContentFormatter.Format(simple, MessageView.Properties).Text;
        await Assert.That(text).Contains("Unknown, because MQTT does not forward it");
        await Assert.That(text).DoesNotContain("Expires");
        await Assert.That(text).DoesNotContain("Topic alias");
        await Assert.That(MessageProperties.Summarize(simple)).IsEqualTo("2026-01-01 00:00:00.000  |  QoS 0  |  2 bytes, Number");
    }

    /// <summary>Checks that the selected view stays selected and that the panel can be emptied.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DetailsKeepSelectedViewAsync()
    {
        var details = new MessageDetailsViewModel();
        await Assert.That(details.View.ToString()).IsEqualTo("Text");
        details.View = details.Views[(int)MessageView.Hex];
        await Assert.That(details.HasMessage).IsFalse();
        await Assert.That(details.Content).IsEmpty();
        details.Show(MessageSamples.Store(Topic, "42"));
        await Assert.That(details.HasMessage).IsTrue();
        await Assert.That(details.Title).IsEqualTo(Topic);
        await Assert.That(details.Summary).Contains("QoS 0");
        await Assert.That(details.Content).StartsWith("000000  34 32");
        await Assert.That(details.Wrapping).IsEqualTo(Avalonia.Media.TextWrapping.NoWrap);
        details.Show(null);
        await Assert.That(details.HasMessage).IsFalse();
        await Assert.That(details.Title).IsEmpty();
    }
}
