// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Verifies that a write bridge ignores a message that arrived before the bridge started.</summary>
internal sealed class OldMessageScenario
{
    /// <summary>The topic that a reader and the bridge use.</summary>
    internal const string Topic = "bridge/old-messages";

    /// <summary>The payload that arrives before the bridge starts.</summary>
    private const string OldPayload = "old";

    /// <summary>The payload that arrives after the bridge started.</summary>
    private const string NewPayload = "new";

    /// <summary>The longest wait for the new message.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The payloads that the bridge handled.</summary>
    private readonly ValueRecorder<string> _payloads = new();

    /// <summary>Starts a bridge on a topic that already has a reader and a message, and sends a second message.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <param name="start">Starts the bridge, which passes its payloads to this scenario.</param>
    /// <returns>A task that represents the assertion.</returns>
    internal static async Task AssertAsync(bool resilient, Func<TopicSender, OldMessageScenario, IDisposable> start)
    {
        var scenario = new OldMessageScenario();
        using var client = new TopicSender(resilient);
        using var reader = client.Messages(Topic).Subscribe(static _ => { });
        await client.SendAsync(Topic, OldPayload);
        using var bridge = start(client, scenario);
        await client.SendAsync(Topic, NewPayload);

        await Assert.That(await scenario._payloads.WaitForCountAsync(1, Timeout)).IsEquivalentTo([NewPayload]);
    }

    /// <summary>Records a payload that the bridge writes.</summary>
    /// <param name="payload">The payload.</param>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal void Record(string payload) => _payloads.Add(payload);

    /// <summary>Records a payload and rejects it, so that the bridge needs no connected device.</summary>
    /// <typeparam name="T">The value type of the bridge.</typeparam>
    /// <param name="payload">The payload.</param>
    /// <returns>This method never returns.</returns>
    /// <exception cref="FormatException">Always thrown.</exception>
    internal T Parse<T>(string payload)
    {
        Record(payload);
        throw new FormatException(payload);
    }
}
