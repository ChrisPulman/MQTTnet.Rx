// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using MQTTnet.Rx.Server.Reactive;
#else
using MQTTnet.Rx.Server;
#endif
using MQTTnet.Server;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the answers of a broker to questions about unknown topics and clients.</summary>
public sealed class ServerQueryContractTests
{
    /// <summary>The name of an unknown client or topic.</summary>
    private const string Unknown = "unknown";

    /// <summary>Verifies that an unknown topic has no message and that unknown clients are failures.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task UnknownNames_FollowDocumentedContractAsync()
    {
        using var server = ServerTestSupport.CreateServer();
        await server.StartAsync();

        await Assert.That(await server.GetRetainedMessage(Unknown).FirstAsync(ServerTestSupport.Timeout)).IsNull();
        await Assert.That(await server.ObserveRetainedMessage(Unknown).FirstAsync(ServerTestSupport.Timeout)).IsNull();
        await Assert.That(async () => await server.GetSession(Unknown).FirstAsync(ServerTestSupport.Timeout))
            .Throws<InvalidOperationException>();
        await Assert.That(async () => await server.ObserveSession(Unknown).FirstAsync(ServerTestSupport.Timeout))
            .Throws<InvalidOperationException>();
        await Assert.That(async () => await server.DisconnectClient(Unknown).FirstAsync(ServerTestSupport.Timeout))
            .Throws<InvalidOperationException>();
    }

    /// <summary>Verifies that MQTTnet supplies no details about a new session.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task PreparingSession_HasNoDetailsAsync()
    {
        var port = ServerTestSupport.ReservePort();
        using var server = ServerTestSupport.CreateServer(port);
        await server.StartAsync();
        var recorder = new SignalRecorder<EventArgs>();
        using var subscription = server.PreparingSession().Subscribe(recorder);

        using var client = await ServerTestSupport.ConnectAsync(port, "client");
        var details = (PreparingSessionEventArgs)await recorder.NextAsync();

        await Assert.That(details.Id).IsNull();
        await Assert.That(details.Items).IsNull();
        await Assert.That(details.Subscriptions).IsEmpty();
    }
}
