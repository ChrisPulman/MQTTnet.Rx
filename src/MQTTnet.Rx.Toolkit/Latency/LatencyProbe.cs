// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Models;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Latency;

/// <summary>Measures the time until the broker answers. A round trip subscribes to a private topic and publishes to it.</summary>
internal sealed class LatencyProbe : IAsyncDisposable
{
    /// <summary>The first levels of the private topics.</summary>
    internal const string TopicPrefix = "mqttnet-rx/latency/";

    /// <summary>The quality of service of the messages, or null to send PINGREQ.</summary>
    private readonly MqttQualityOfServiceLevel? _qualityOfService;

    /// <summary>Observes the received messages.</summary>
    private readonly IDisposable _messages;

    /// <summary>The size of a payload in bytes.</summary>
    private readonly int _payloadSize;

    /// <summary>The measured session.</summary>
    private readonly IToolkitSession _session;

    /// <summary>Measures the time.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>The topic that only this probe uses.</summary>
    private readonly string _topic = $"{TopicPrefix}{Guid.NewGuid():N}";

    /// <summary>The message that has not returned yet.</summary>
    private volatile LatencyAnswer? _answer;

    /// <summary>Initializes a new instance of the <see cref="LatencyProbe"/> class.</summary>
    /// <param name="session">The connected session.</param>
    /// <param name="timeProvider">Measures the time.</param>
    /// <param name="qualityOfService">The quality of service of the messages, or null to send PINGREQ.</param>
    /// <param name="payloadSize">The size of a payload in bytes. The number of the message can need more.</param>
    internal LatencyProbe(IToolkitSession session, TimeProvider timeProvider, MqttQualityOfServiceLevel? qualityOfService, int payloadSize)
    {
        _session = session;
        _timeProvider = timeProvider;
        _qualityOfService = qualityOfService;
        _payloadSize = payloadSize;
        _messages = session.Messages.SubscribePrimitives(observed =>
        {
            if (observed.Origin == MessageOrigin.Client && string.Equals(observed.Message.Topic, _topic, StringComparison.Ordinal))
            {
                _answer?.Receive(observed.Message.RawPayload, timeProvider.GetTimestamp());
            }
        });
    }

    /// <summary>Removes the subscription.</summary>
    /// <returns>The asynchronous operation.</returns>
    public async ValueTask DisposeAsync()
    {
        _messages.Dispose();
        foreach (var entry in _session.Subscriptions.Entries)
        {
            if (string.Equals(entry.Request.TopicFilter, _topic, StringComparison.Ordinal))
            {
                await UnsubscribeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Subscribes to the private topic and makes one exchange. The first exchange is slower than the others, because it also loads code.</summary>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The time until the answer.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened, or the broker refused the subscription.</exception>
    internal async Task<TimeSpan> PrepareAsync(CancellationToken cancellationToken)
    {
        if (_qualityOfService is { } qualityOfService)
        {
            _ = await _session.SubscribeAsync(new(_topic, qualityOfService), cancellationToken).ConfigureAwait(false);
        }

        return await MeasureAsync(0, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Measures one exchange.</summary>
    /// <param name="number">The number of the measurement, which makes the payload unique.</param>
    /// <param name="cancellationToken">Ends the wait for the answer.</param>
    /// <returns>The time until the answer.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened, or the broker refused the message.</exception>
    internal async Task<TimeSpan> MeasureAsync(long number, CancellationToken cancellationToken)
    {
        if (_qualityOfService is not { } qualityOfService)
        {
            return await _session.PingAsync(cancellationToken).ConfigureAwait(false);
        }

        var payload = Encoding.ASCII.GetBytes(number.ToString(CultureInfo.InvariantCulture).PadRight(_payloadSize, '.'));
        var answer = new LatencyAnswer(payload);
        _answer = answer;
        var start = _timeProvider.GetTimestamp();
        _ = await _session.PublishWithoutLogAsync(
            new() { Topic = _topic, QualityOfServiceLevel = qualityOfService, Payload = new(payload) },
            cancellationToken).ConfigureAwait(false);
        return _timeProvider.GetElapsedTime(start, await answer.Arrival.WaitAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Removes the subscription from the broker and from the list.</summary>
    /// <returns>The asynchronous operation.</returns>
    private async Task UnsubscribeAsync()
    {
        try
        {
            await _session.UnsubscribeAsync(_topic, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The connection is lost, so the subscription must not return after a reconnect.
            _session.Subscriptions.Remove(_topic);
        }
    }
}
