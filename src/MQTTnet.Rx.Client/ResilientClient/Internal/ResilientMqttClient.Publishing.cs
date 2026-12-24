// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.Logger;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Contains the publisher of the resilient MQTT client.</summary>
internal sealed partial class ResilientMqttClient
{
    /// <summary>The message whose failed attempts are counted.</summary>
    private Guid _failedMessageId;

    /// <summary>The number of failed attempts of the oldest message.</summary>
    private int _failedPublishAttempts;

    /// <summary>Publishes queued messages in order while the client is connected.</summary>
    /// <param name="cancellationToken">Ends the publisher.</param>
    /// <returns>A task that completes when the publisher ended.</returns>
    /// <remarks>The oldest message stays in the queue until its outcome is known. This keeps the order and the queue
    /// limit, and lets the overflow strategy find the oldest message.</remarks>
    internal async Task PublishQueuedMessagesAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested && InternalClient.IsConnected)
            {
                var message = await _messageQueue.PeekAsync(cancellationToken).ConfigureAwait(false);
                if (await TryPublishQueuedMessageAsync(message, cancellationToken).ConfigureAwait(false))
                {
                    continue;
                }

                var options = Options!;
                await Task.Delay(TimerLimits.Limit(options.PublishRetryDelay), options.TimeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            _logger.Error(exception, "Error while publishing queued application messages.");
        }

        _logger.Verbose("Stopped publishing messages.");
    }

    /// <summary>Tries to publish the oldest message and reports the outcome.</summary>
    /// <param name="message">The queued message.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns><see langword="true"/> when the message left the queue.</returns>
    internal async Task<bool> TryPublishQueuedMessageAsync(ResilientMqttApplicationMessage message, CancellationToken cancellationToken)
    {
        var attempt = await AttemptPublishAsync(message, cancellationToken).ConfigureAwait(false);
        if (attempt.Outcome == PublishOutcome.Failed && IsAttemptLimitReached(message))
        {
            attempt = attempt with { Outcome = PublishOutcome.Undeliverable };
        }

        var hasLeftQueue = attempt.Outcome is not (PublishOutcome.Failed or PublishOutcome.NotSent);
        if (hasLeftQueue)
        {
            await RemoveQueuedMessageAsync(message).ConfigureAwait(false);
            using var scope = EnterCallback();
            RaisePendingCountChanged();
        }

        if (attempt.Outcome != PublishOutcome.Expired)
        {
            var processed = new ApplicationMessageProcessedEventArgs(message, attempt.Exception, attempt.Result);
            await RaiseAsync(ApplicationMessageProcessedEvent, _applicationMessageProcessedEvent, processed, true).ConfigureAwait(false);
        }

        if (GetSkipReason(attempt.Outcome) is { } reason)
        {
            var skipped = new ApplicationMessageSkippedEventArgs(message, reason);
            await RaiseAsync(ApplicationMessageSkippedEvent, _applicationMessageSkippedEvent, skipped, true).ConfigureAwait(false);
        }

        return hasLeftQueue;
    }

    /// <summary>Gets the reason to report for a dropped message.</summary>
    /// <param name="outcome">The outcome of the attempt.</param>
    /// <returns>The reason, or <see langword="null"/> when the message was not dropped.</returns>
    private static ApplicationMessageSkipReason? GetSkipReason(PublishOutcome outcome) => outcome switch
    {
        PublishOutcome.Vetoed => ApplicationMessageSkipReason.Vetoed,
        PublishOutcome.Expired => ApplicationMessageSkipReason.Expired,
        PublishOutcome.Undeliverable => ApplicationMessageSkipReason.Undeliverable,
        _ => null,
    };

    /// <summary>Determines whether a refused message should be sent again.</summary>
    /// <param name="result">The refusal.</param>
    /// <returns><see langword="true"/> when the reason can pass.</returns>
    private static bool IsTemporaryRefusal(MqttClientPublishResult result) => result.ReasonCode is
        MqttClientPublishReasonCode.UnspecifiedError
        or MqttClientPublishReasonCode.ImplementationSpecificError
        or MqttClientPublishReasonCode.PacketIdentifierInUse
        or MqttClientPublishReasonCode.QuotaExceeded;

    /// <summary>Intercepts and sends a message once.</summary>
    /// <param name="message">The queued message.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The outcome.</returns>
    private async Task<PublishAttempt> AttemptPublishAsync(ResilientMqttApplicationMessage message, CancellationToken cancellationToken)
    {
        try
        {
            if (!await ShouldPublishAsync(message).ConfigureAwait(false))
            {
                return new(PublishOutcome.Vetoed, null, null);
            }
        }
        catch (Exception exception)
        {
            _logger.Error(exception, "The interceptor of application message ({0}) failed.", message.Id);
            return new(PublishOutcome.Failed, exception, null);
        }

        try
        {
            var options = Options!;
            var applicationMessage = QueuedMessageExpiry.GetUnexpiredMessage(message, options.TimeProvider.GetUtcNow());
            if (applicationMessage is null && message.ApplicationMessage is not null)
            {
                return new(PublishOutcome.Expired, null, null);
            }

            ThrowIfTooLarge(applicationMessage);
            using var publishTimeout = NewTimeoutToken(cancellationToken);
            var result = await SendMessageAsync(applicationMessage!, publishTimeout.Token).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                return new(PublishOutcome.Delivered, null, result);
            }

            var refusal = new MqttPublishRejectedException(result);
            _logger.Warning(refusal, "Publishing application message ({0}) failed.", message.Id);
            using var scope = EnterCallback();
            var isTemporary = options.ShouldRetryPublish is { } shouldRetry ? shouldRetry(result) : IsTemporaryRefusal(result);
            return new(isTemporary ? PublishOutcome.Failed : PublishOutcome.Undeliverable, refusal, result);
        }
        catch (Exception exception)
        {
            _logger.Warning(exception, "Publishing application message ({0}) failed.", message.Id);
            return new(GetFailureOutcome(message, exception, cancellationToken), exception, null);
        }
    }

    /// <summary>Sends one message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The answer of the server.</returns>
    private async Task<MqttClientPublishResult> SendMessageAsync(MqttApplicationMessage message, CancellationToken cancellationToken)
    {
        // Packet inspectors of the underlying client run inside this call.
        using var scope = EnterCallback();
        var publishing = InternalClient.PublishAsync(message, cancellationToken);
        scope.MarkAwaited();
        return await publishing.ConfigureAwait(false);
    }

    /// <summary>Determines what happens to a message that could not be sent.</summary>
    /// <param name="message">The message.</param>
    /// <param name="exception">The failure.</param>
    /// <param name="cancellationToken">The token that canceled the attempt when the publisher stops.</param>
    /// <returns>The outcome.</returns>
    private PublishOutcome GetFailureOutcome(ResilientMqttApplicationMessage message, Exception exception, CancellationToken cancellationToken)
    {
        // A stop closes the connection before it ends the publisher, which is no failure of the message.
        if (exception is MqttClientNotConnectedException || cancellationToken.IsCancellationRequested || _run is { IsStopRequested: true })
        {
            return PublishOutcome.NotSent;
        }

        var isLost = exception is MqttCommunicationException
            && message.ApplicationMessage?.QualityOfServiceLevel == MqttQualityOfServiceLevel.AtMostOnce;
        var isPermanent = IsUnsupported(exception)
            || (exception is MqttProtocolViolationException && !OutboundPacketCheck.IsSendable(message.ApplicationMessage!, _maximumPacketSize));
        return isLost || isPermanent ? PublishOutcome.Undeliverable : PublishOutcome.Failed;
    }

    /// <summary>Counts a failed attempt.</summary>
    /// <param name="message">The message that failed.</param>
    /// <returns><see langword="true"/> when no further attempt is allowed.</returns>
    private bool IsAttemptLimitReached(ResilientMqttApplicationMessage message)
    {
        if (_failedMessageId != message.Id)
        {
            _failedMessageId = message.Id;
            _failedPublishAttempts = 0;
        }

        _failedPublishAttempts++;
        var limit = Options!.MaxPublishAttempts;
        return limit > 0 && _failedPublishAttempts >= limit;
    }

    /// <summary>Rejects a message that the server would answer with a disconnect.</summary>
    /// <param name="message">The message.</param>
    /// <exception cref="MqttProtocolViolationException">The message is larger than the maximum packet size of the server.</exception>
    private void ThrowIfTooLarge(MqttApplicationMessage? message)
    {
        if (_maximumPacketSize == 0 || message is null)
        {
            return;
        }

        var packetSize = MqttServerCapabilities.MeasurePacket(message);
        if (packetSize > _maximumPacketSize)
        {
            throw new MqttProtocolViolationException(
                $"The packet has {packetSize} bytes, but the server accepts at most {_maximumPacketSize} bytes.");
        }
    }

    /// <summary>Asks the interceptors whether a message should be published.</summary>
    /// <param name="message">The queued message.</param>
    /// <returns><see langword="true"/> when no interceptor rejected the message.</returns>
    private async Task<bool> ShouldPublishAsync(ResilientMqttApplicationMessage message)
    {
        if (InterceptingPublishMessageEvent is null && !_interceptingPublishMessageEvent.HasHandlers)
        {
            return true;
        }

        var eventArgs = new InterceptingPublishMessageEventArgs(message);
        using (EnterCallback())
        {
            InterceptingPublishMessageEvent?.Invoke(this, eventArgs);
        }

        using var scope = EnterCallback();
        await InvokeHandlersAsync(_interceptingPublishMessageEvent, eventArgs, scope).ConfigureAwait(false);
        return eventArgs.AcceptPublish;
    }

    /// <summary>Starts a publisher that replaces the previous one.</summary>
    private void StartPublishing()
    {
        var publisher = new BackgroundOperation();
        BackgroundOperation? previous;
        lock (_lifecycleLock)
        {
            previous = _publisher;
            _publisher = publisher;
        }

        previous?.RequestStop();
        _ = Task.Run(() => ExecutePublisherAsync(publisher, previous), CancellationToken.None);
    }

    /// <summary>Runs a publisher after the previous one ended, so that no message is sent twice.</summary>
    /// <param name="publisher">The publisher.</param>
    /// <param name="previous">The replaced publisher, if any.</param>
    /// <returns>A task that completes when the publisher ended.</returns>
    private async Task ExecutePublisherAsync(BackgroundOperation publisher, BackgroundOperation? previous)
    {
        // The publisher must not belong to a callback of the code that started it.
        _callback.Value = null;
        try
        {
            if (previous is not null)
            {
                await previous.Completion.ConfigureAwait(false);
            }

            await PublishQueuedMessagesAsync(publisher.StopToken).ConfigureAwait(false);
        }
        finally
        {
            publisher.Dispose();
        }
    }

    /// <summary>Requests the end of the publisher.</summary>
    /// <returns>A task that completes when the publisher ended or, inside a callback of the publisher, when the publisher
    /// waits for it.</returns>
    private Task StopPublishing()
    {
        BackgroundOperation? publisher;
        lock (_lifecycleLock)
        {
            publisher = _publisher;
            publisher?.RequestStop();
        }

        return publisher is null ? Task.CompletedTask : WaitForAsync(publisher, CancellationToken.None);
    }
}
