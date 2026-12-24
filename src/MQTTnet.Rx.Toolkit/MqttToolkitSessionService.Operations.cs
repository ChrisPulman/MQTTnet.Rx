// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Diagnostics;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Monitoring;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit;

/// <summary>Exchanges MQTT packets on the open connection.</summary>
internal sealed partial class MqttToolkitSessionService
{
    /// <summary>The displayed name of publishing.</summary>
    private const string PublishOperation = "Publish";

    /// <inheritdoc/>
    public async Task<TimeSpan> PingAsync(CancellationToken cancellationToken)
    {
        var connection = RequireConnection();
        var start = _timeProvider.GetTimestamp();
        await connection.ExchangeAsync("Ping", connection.Client.PingAsync, cancellationToken).ConfigureAwait(false);
        return _timeProvider.GetElapsedTime(start);
    }

    /// <inheritdoc/>
    public async Task<MqttClientPublishResult> PublishAsync(MqttApplicationMessage message, CancellationToken cancellationToken)
    {
        var result = await PublishWithoutLogAsync(message, cancellationToken).ConfigureAwait(false);
        var level = result.ReasonCode == MqttClientPublishReasonCode.NoMatchingSubscribers ? ToolkitLogLevel.Warning : ToolkitLogLevel.Info;
        var reason = MqttReasonDescriber.Describe(result.ReasonCode, result.ReasonString, result.UserProperties);
        _outputs.Write(level, PublishOperation, $"{message.Topic} -> {reason}.");
        return result;
    }

    /// <inheritdoc/>
    public async Task<MqttClientPublishResult> PublishWithoutLogAsync(MqttApplicationMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var connection = RequireConnection();
        WarnAboutLimits(PublishOperation, connection.Capabilities.Validate(message));
        var result = await connection.ExchangeAsync(
            PublishOperation,
            token => connection.Client.PublishAsync(message, token),
            cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            return result;
        }

        var reason = MqttReasonDescriber.Describe(result.ReasonCode, result.ReasonString, result.UserProperties);
        throw new InvalidOperationException($"Publish failed for {message.Topic}: {reason}.");
    }

    /// <inheritdoc/>
    public async Task SendEnhancedAuthenticationExchangeDataAsync(EnhancedAuthenticationStepViewModel step, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(step);
        var connection = RequireConnection();
        if (step.ReasonCode == MqttAuthenticateReasonCode.Success)
        {
            throw new InvalidOperationException("Only an MQTT server can send authentication success.");
        }

        if (step.ReasonCode == MqttAuthenticateReasonCode.ReAuthenticate
            && connection.Options.EnhancedAuthenticationHandler is ScriptedEnhancedAuthenticationHandler handler)
        {
            handler.Reset();
        }

        var data = new MqttEnhancedAuthenticationExchangeData
        {
            AuthenticationData = MqttPayloadEncoding.BuildBytes(step.Data, step.DataFormat),
            ReasonCode = step.ReasonCode,
            ReasonString = step.Reason,
        };
        const string operation = "Authentication";
        await connection.ExchangeAsync(
            operation,
            token => connection.Client.SendEnhancedAuthenticationExchangeDataAsync(data, token),
            cancellationToken).ConfigureAwait(false);
        _outputs.Write(ToolkitLogLevel.Info, operation, $"Enhanced-authentication exchange data sent with reason {step.ReasonCode}.");
    }

    /// <inheritdoc/>
    public Task<SubscriptionEntry> SubscribeAsync(SubscriptionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SubscribeCoreAsync(RequireConnection(), request, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task UnsubscribeAsync(string topicFilter, CancellationToken cancellationToken)
    {
        const string operation = "Unsubscribe";
        var connection = RequireConnection();
        var options = new MqttClientUnsubscribeOptionsBuilder().WithTopicFilter(topicFilter).Build();
        var result = await connection.ExchangeAsync(
            operation,
            token => connection.Client.UnsubscribeAsync(options, token),
            cancellationToken).ConfigureAwait(false);
        foreach (var item in result.Items)
        {
            var reason = MqttReasonDescriber.Describe(item.ResultCode, result.ReasonString, result.UserProperties);
            if (item.ResultCode >= MqttClientUnsubscribeResultCode.UnspecifiedError)
            {
                throw new InvalidOperationException($"Unsubscribe failed for {topicFilter}: {reason}.");
            }

            _outputs.Write(ToolkitLogLevel.Info, operation, $"{topicFilter} -> {reason}.");
        }

        Subscriptions.Remove(topicFilter);
    }

    /// <summary>Creates the SUBSCRIBE options of one request.</summary>
    /// <param name="request">The requested subscription.</param>
    /// <returns>The client options.</returns>
    private static MqttClientSubscribeOptions CreateSubscribeOptions(SubscriptionRequest request)
    {
        var builder = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(filter => filter
                .WithTopic(request.TopicFilter)
                .WithQualityOfServiceLevel(request.QualityOfService)
                .WithNoLocal(request.NoLocal)
                .WithRetainAsPublished(request.RetainAsPublished)
                .WithRetainHandling(request.RetainHandling));
        if (request.Identifier != 0)
        {
            _ = builder.WithSubscriptionIdentifier(request.Identifier);
        }

        foreach (var property in request.UserProperties)
        {
            _ = builder.WithUserProperty(property.Key, Encoding.UTF8.GetBytes(property.Value).AsMemory());
        }

        return builder.Build();
    }

    /// <summary>Returns the current connection.</summary>
    /// <returns>The connection.</returns>
    /// <exception cref="InvalidOperationException">No connection has been opened.</exception>
    private ClientConnection RequireConnection() =>
        _supervisor?.Connection ?? throw new InvalidOperationException("Connect before using MQTT operations.");

    /// <summary>Restores the subscriptions after an automatic reconnect.</summary>
    /// <param name="connection">The restored connection.</param>
    /// <param name="isSessionPresent">Whether the broker kept the subscriptions.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The asynchronous operation.</returns>
    private async Task RestoreSubscriptionsAsync(ClientConnection connection, bool isSessionPresent, CancellationToken cancellationToken)
    {
        if (isSessionPresent)
        {
            Subscriptions.ChangeState(SubscriptionState.Suspended, SubscriptionState.Active);
            return;
        }

        foreach (var entry in Subscriptions.Entries)
        {
            if (entry.State != SubscriptionState.Suspended)
            {
                continue;
            }

            try
            {
                _ = await SubscribeCoreAsync(connection, entry.Request, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _outputs.Write(ToolkitLogLevel.Error, "Subscribe", exception.Message, exception);
            }
        }
    }

    /// <summary>Subscribes on a connection and stores the broker's answer.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="request">The requested subscription.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The listed subscription.</returns>
    /// <exception cref="InvalidOperationException">The broker refused the filter.</exception>
    private async Task<SubscriptionEntry> SubscribeCoreAsync(ClientConnection connection, SubscriptionRequest request, CancellationToken cancellationToken)
    {
        const string operation = "Subscribe";
        var options = CreateSubscribeOptions(request);
        WarnAboutLimits(operation, connection.Capabilities.Validate(options));
        var result = await connection.ExchangeAsync(
            operation,
            token => connection.Client.SubscribeAsync(options, token),
            cancellationToken).ConfigureAwait(false);
        var resultCode = MqttClientSubscribeResultCode.UnspecifiedError;
        foreach (var item in result.Items)
        {
            resultCode = item.ResultCode;
        }

        var entry = Subscriptions.Store(request, resultCode);
        var reason = MqttReasonDescriber.Describe(resultCode, result.ReasonString, result.UserProperties);
        if (entry.State == SubscriptionState.Refused)
        {
            throw new InvalidOperationException(
                $"Subscribe failed for {request.TopicFilter}: {reason}.",
                new MqttSubscriptionRejectedException(result));
        }

        _outputs.Write(ToolkitLogLevel.Info, operation, $"{request.TopicFilter} -> {reason}.");
        return entry;
    }

    /// <summary>Warns about a request that the broker would refuse. It is sent anyway, because the answer helps to find the fault.</summary>
    /// <param name="operation">The displayed operation name.</param>
    /// <param name="violations">The conflicts with the announced limits.</param>
    private void WarnAboutLimits(string operation, IReadOnlyList<MqttCapabilityViolation> violations)
    {
        foreach (var violation in violations)
        {
            _outputs.Write(ToolkitLogLevel.Warning, operation, violation.Detail);
        }
    }
}
