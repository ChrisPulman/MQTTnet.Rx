// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the notations of WebSocket cookies.</summary>
public sealed class WebSocketCookieTests
{
    /// <summary>Checks that cookies can be separated as the editor describes and by line breaks.</summary>
    /// <param name="text">The entered text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("session=abc=def; mode=test")]
    [Arguments("session=abc=def\r\nmode=test")]
    [Arguments(" session = abc=def ;\n mode=test; ")]
    public async Task SeparatorsOfEditorAreAcceptedAsync(string text)
    {
        const int expectedCookies = 2;
        var address = new Uri("ws://localhost/mqtt");
        var cookies = MqttOptionTextParser.ParseCookies(text, address).GetCookies(address);
        await Assert.That(cookies).Count().IsEqualTo(expectedCookies);
        await Assert.That(cookies["session"]!.Value).IsEqualTo("abc=def");
        await Assert.That(cookies["mode"]!.Value).IsEqualTo("test");
    }
}
