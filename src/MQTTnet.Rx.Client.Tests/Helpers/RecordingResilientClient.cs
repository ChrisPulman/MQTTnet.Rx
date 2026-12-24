// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Packets;
using NSubstitute;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Provides a resilient client that records the filters it is asked to subscribe to.</summary>
internal sealed class RecordingResilientClient : IDisposable
{
    /// <summary>The longest time a test waits for the requests.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>Signals the last expected subscribe request.</summary>
    private readonly TaskCompletionSource _subscribed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Initializes a new instance of the <see cref="RecordingResilientClient"/> class.</summary>
    /// <param name="count">The number of filters that ends the wait for requests.</param>
    internal RecordingResilientClient(int count)
    {
        _ = Client.ApplicationMessageReceived.Returns(Messages);
        _ = Client.SubscribeAsync(
            Arg.Do<IEnumerable<MqttTopicFilter>>(filters =>
            {
                Filters.AddRange(filters);
                if (Filters.Count == count)
                {
                    _subscribed.SetResult();
                }
            }),
            Arg.Any<CancellationToken>());
    }

    /// <summary>Gets the client.</summary>
    internal IResilientMqttClient Client { get; } = Substitute.For<IResilientMqttClient>();

    /// <summary>Gets the requested filters.</summary>
    internal List<MqttTopicFilter> Filters { get; } = [];

    /// <summary>Gets the received messages.</summary>
    internal TestSignal<MqttApplicationMessageReceivedEventArgs> Messages { get; } = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        Messages.Dispose();
        Client.Dispose();
    }

    /// <summary>Waits for the last expected subscribe request.</summary>
    /// <returns>A task that completes with the request.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal Task WaitForSubscribeAsync() => _subscribed.Task.WaitAsync(WaitLimit);
}
