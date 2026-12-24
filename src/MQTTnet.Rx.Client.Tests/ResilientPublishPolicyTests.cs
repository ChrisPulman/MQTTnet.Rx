// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies what the resilient client does with messages that cannot be published.</summary>
[NotInParallel]
public sealed class ResilientPublishPolicyTests
{
    /// <summary>The topic of the message that fails.</summary>
    private const string Failing = "policy/failing";

    /// <summary>The topic of the message behind it.</summary>
    private const string Following = "policy/following";

    /// <summary>The number of attempts before a message is dropped.</summary>
    private const int AttemptLimit = 3;

    /// <summary>The expiry interval in seconds.</summary>
    private const uint ExpiryInterval = 60;

    /// <summary>The time a message waits before its expiry in seconds.</summary>
    private const int WaitingTime = 20;

    /// <summary>The largest packet that the scripted server accepts.</summary>
    private const uint MaximumPacketSize = 64;

    /// <summary>A reason code that MQTT does not define for publications.</summary>
    private const int UnknownReasonCode = 130;

    /// <summary>The delay between two attempts.</summary>
    private static readonly TimeSpan RetryDelay = TimeSpan.FromHours(1);

    /// <summary>The scripted connection loss.</summary>
    private static readonly MqttCommunicationException ConnectionLoss = new("scripted loss");

    /// <summary>A refusal that repeats with each attempt drops the message at once.</summary>
    /// <param name="reasonCode">The refusal.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(MqttClientPublishReasonCode.NotAuthorized)]
    [Arguments(MqttClientPublishReasonCode.TopicNameInvalid)]
    [Arguments(MqttClientPublishReasonCode.PayloadFormatInvalid)]
    [Arguments((MqttClientPublishReasonCode)UnknownReasonCode)]
    public async Task PermanentRefusal_DropsTheMessageAsync(MqttClientPublishReasonCode reasonCode)
    {
        using var run = new ScriptedRun();
        run.Transport.PublishHandler = (message, _) => Task.FromResult(CreateResult(message, reasonCode));

        await run.PublishBothAsync(Support.CreateOptions());

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Following}");
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Undeliverable}");
        var refused = run.Processed.ToArray()[0];
        await Assert.That(refused.IsSuccess).IsFalse();
        await Assert.That(refused.PublishResult!.ReasonCode).IsEqualTo(reasonCode);
        await Assert.That(((MqttPublishRejectedException)refused.Exception!).PublishResult).IsSameReferenceAs(refused.PublishResult);
    }

    /// <summary>A refusal that can pass keeps the message at the head of the queue.</summary>
    /// <param name="reasonCode">The refusal.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(MqttClientPublishReasonCode.UnspecifiedError)]
    [Arguments(MqttClientPublishReasonCode.ImplementationSpecificError)]
    [Arguments(MqttClientPublishReasonCode.PacketIdentifierInUse)]
    [Arguments(MqttClientPublishReasonCode.QuotaExceeded)]
    public async Task TemporaryRefusal_RepeatsTheMessageAsync(MqttClientPublishReasonCode reasonCode)
    {
        var timeProvider = new RecordingTimeProvider();
        using var run = new ScriptedRun();
        run.Transport.PublishHandler = (message, _) =>
            Task.FromResult(CreateResult(message, run.Transport.PublishedMessages.Count < AttemptLimit ? reasonCode : MqttClientPublishReasonCode.Success));

        await run.PublishBothAsync(Support.CreateOptions(options =>
        {
            options.PublishRetryDelay = RetryDelay;
            options.TimeProvider = timeProvider;
        }));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Failing},{Failing},{Following}");
        await Assert.That(run.GetSkipped()).IsEqualTo(string.Empty);
        await Assert.That(timeProvider.GetDelays()).IsEqualTo($"{RetryDelay},{RetryDelay}");
    }

    /// <summary>The application decides which refusals are repeated.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RetryPolicy_ReplacesTheDefaultDecisionAsync()
    {
        using var run = new ScriptedRun();
        run.Transport.PublishHandler = (message, _) => Task.FromResult(CreateResult(
            message,
            run.Transport.PublishedMessages.Count == 1 ? MqttClientPublishReasonCode.NotAuthorized : MqttClientPublishReasonCode.QuotaExceeded));

        await run.PublishBothAsync(Support.CreateOptions(static options =>
        {
            options.PublishRetryDelay = TimeSpan.Zero;
            options.ShouldRetryPublish = static result => result.ReasonCode == MqttClientPublishReasonCode.NotAuthorized;
        }));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Failing},{Following}");
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Undeliverable}");
    }

    /// <summary>A message that always fails leaves the queue after the configured number of attempts.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task AttemptLimit_DropsAPoisonMessageAsync()
    {
        using var run = new ScriptedRun();
        run.Transport.PublishHandler = static (message, _) => message.Topic == Failing
            ? Task.FromException<MqttClientPublishResult>(ConnectionLoss)
            : Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success));

        await run.PublishBothAsync(Support.CreateOptions(static options =>
        {
            options.PublishRetryDelay = TimeSpan.Zero;
            options.MaxPublishAttempts = AttemptLimit;
        }));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Failing},{Failing},{Following}");
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Undeliverable}");
    }

    /// <summary>The attempts of one message do not count for the next one.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task AttemptLimit_CountsEachMessageSeparatelyAsync()
    {
        using var run = new ScriptedRun();
        run.Transport.PublishHandler = (_, _) => run.Transport.PublishedMessages.Count % AttemptLimit == 0
            ? Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success))
            : Task.FromException<MqttClientPublishResult>(ConnectionLoss);

        await run.PublishBothAsync(Support.CreateOptions(static options =>
        {
            options.PublishRetryDelay = TimeSpan.Zero;
            options.MaxPublishAttempts = AttemptLimit;
        }));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Failing},{Failing},{Following},{Following},{Following}");
        await Assert.That(run.GetSkipped()).IsEqualTo(string.Empty);
    }

    /// <summary>A message that is larger than the server allows is never sent.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task OversizedMessage_IsDroppedWithoutAPublishAsync()
    {
        using var run = new ScriptedRun();
        run.Transport.ConnectHandler = static (_, _) => Task.FromResult(new MqttClientConnectResult { MaximumPacketSize = MaximumPacketSize });
        var oversized = Support.CreateMessage(Failing);
        oversized.ApplicationMessage!.Payload = new(new byte[MaximumPacketSize]);

        await run.PublishAsync(Support.CreateOptions(), oversized, Support.CreateMessage(Following));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo(Following);
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Undeliverable}");
        await Assert.That(run.Processed.ToArray()[0].Exception).IsTypeOf<MqttProtocolViolationException>();
    }

    /// <summary>The packet size limit includes the header and the properties of a message.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PacketSizeLimit_IncludesTheHeadersAsync()
    {
        using var run = new ScriptedRun();
        run.Transport.ConnectHandler = static (_, _) => Task.FromResult(new MqttClientConnectResult { MaximumPacketSize = MaximumPacketSize });
        var oversized = Support.CreateMessage(Failing);
        oversized.ApplicationMessage!.Payload = new(new byte[MaximumPacketSize - Failing.Length]);
        var described = Support.CreateMessage(Failing);
        described.ApplicationMessage!.ContentType = new('x', (int)MaximumPacketSize);

        await run.PublishAsync(Support.CreateOptions(), oversized, described, Support.CreateMessage(Following));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo(Following);
        await Assert.That(run.Processed.Count).IsEqualTo(AttemptLimit);
    }

    /// <summary>A protocol violation of the server closes the connection but does not drop the message.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ProtocolViolationOfTheServer_RepeatsTheMessageAsync()
    {
        using var run = new ScriptedRun();
        run.Transport.PublishHandler = (_, _) => run.Transport.PublishedMessages.Count == 1
            ? Task.FromException<MqttClientPublishResult>(new MqttProtocolViolationException("scripted inbound packet"))
            : Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success));

        await run.PublishBothAsync(Support.CreateOptions(static options => options.PublishRetryDelay = TimeSpan.Zero));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Failing},{Following}");
        await Assert.That(run.GetSkipped()).IsEqualTo(string.Empty);
    }

    /// <summary>A message that breaks the protocol is dropped at once.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ProtocolViolationOfTheMessage_DropsTheMessageAsync()
    {
        using var run = new ScriptedRun();
        var message = Support.CreateMessage(Failing);
        message.ApplicationMessage!.ContentType = new('x', ushort.MaxValue + 1);
        run.Transport.PublishHandler = static (message, _) => message.ContentType is null
            ? Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success))
            : Task.FromException<MqttClientPublishResult>(new MqttProtocolViolationException("scripted length"));

        await run.PublishAsync(Support.CreateOptions(), message, Support.CreateMessage(Following));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Following}");
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Undeliverable}");
    }

    /// <summary>A message object that is queued again gets its complete expiry interval.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ExpiryInterval_StartsAgainForAReusedMessageAsync()
    {
        var timeProvider = new RecordingTimeProvider();
        var options = Support.CreateOptions(options => options.TimeProvider = timeProvider);
        var message = CreateExpiringMessage(Following);
        using var run = new ScriptedRun();

        await run.PublishAsync(options, message);
        timeProvider.UtcNow += TimeSpan.FromSeconds(ExpiryInterval + 1);
        await run.PublishAsync(options, message);

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Following},{Following}");
        await Assert.That(run.Transport.PublishedMessages.ToArray()[1].MessageExpiryInterval).IsEqualTo(ExpiryInterval);
    }

    /// <summary>A message that waited too long is dropped, and a younger one is sent with its remaining lifetime.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ExpiryInterval_IncludesTheTimeInTheQueueAsync()
    {
        var timeProvider = new RecordingTimeProvider();
        using var run = new ScriptedRun();
        await run.Client.StartAsync(Support.CreateOptions(options => options.TimeProvider = timeProvider));
        await run.Client.StopAsync();
        await run.Client.EnqueueAsync(CreateExpiringMessage(Failing));
        timeProvider.UtcNow += TimeSpan.FromSeconds(ExpiryInterval - WaitingTime);
        await run.Client.EnqueueAsync(CreateExpiringMessage(Following));
        timeProvider.UtcNow += TimeSpan.FromSeconds(WaitingTime);

        await run.PublishAsync(Support.CreateOptions(options => options.TimeProvider = timeProvider), CreateExpiringMessage("policy/new"));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Following},policy/new");
        var published = run.Transport.PublishedMessages.ToArray();
        await Assert.That(published[0].MessageExpiryInterval).IsEqualTo(ExpiryInterval - WaitingTime);
        await Assert.That(published[1].MessageExpiryInterval).IsEqualTo(ExpiryInterval);
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Expired}");
        await Assert.That(run.Processed.Count).IsEqualTo(published.Length);
    }

    /// <summary>Public interceptors can change or reject a message.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task Interceptors_ChangeAndRejectMessagesAsync()
    {
        using var run = new ScriptedRun();
        var observed = new ConcurrentQueue<string>();
        using var classic = run.Client.InterceptingPublishMessage.Subscribe(args => observed.Enqueue(args.ApplicationMessage.ApplicationMessage!.Topic));
        using var awaited = run.Client.RegisterInterceptingPublishMessageHandler(static (args, _) =>
        {
            args.AcceptPublish = args.ApplicationMessage.ApplicationMessage!.Topic != Failing;
            args.ApplicationMessage.ApplicationMessage.Retain = true;
            return ValueTask.CompletedTask;
        });

        await run.PublishBothAsync(Support.CreateOptions());

        await Assert.That(run.GetPublishedTopics()).IsEqualTo(Following);
        await Assert.That(run.Transport.PublishedMessages.ToArray()[0].Retain).IsTrue();
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Vetoed}");
        await Assert.That(string.Join(',', observed)).IsEqualTo($"{Failing},{Following}");
    }

    /// <summary>A failing interceptor does not publish the message and does not end the publisher.</summary>
    /// <param name="isAwaited">Whether the interceptor is an awaited handler.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task InterceptorFailure_CountsAsAFailedAttemptAsync(bool isAwaited)
    {
        using var run = new ScriptedRun();
        using var awaited = isAwaited ? run.Client.RegisterInterceptingPublishMessageHandler(static (args, _) =>
        {
            FailForMessage(args);
            return ValueTask.CompletedTask;
        }) : null;
        if (!isAwaited)
        {
            run.Client.InterceptingPublishMessageEvent += static (_, args) => FailForMessage(args);
        }

        await run.PublishBothAsync(Support.CreateOptions(static options =>
        {
            options.PublishRetryDelay = TimeSpan.Zero;
            options.MaxPublishAttempts = AttemptLimit;
        }));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo(Following);
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Undeliverable}");
        await Assert.That(run.Processed.Count).IsEqualTo(AttemptLimit + 1);
    }

    /// <summary>A message that QoS 0 lost with the connection is reported and not sent again.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LostMessageWithoutAcknowledgement_IsReportedAsync()
    {
        using var run = new ScriptedRun();
        run.Transport.PublishHandler = static (message, _) => message.Topic == Failing
            ? Task.FromException<MqttClientPublishResult>(ConnectionLoss)
            : Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success));
        var message = new ResilientMqttApplicationMessage { ApplicationMessage = new() { Topic = Failing, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtMostOnce } };

        await run.PublishAsync(Support.CreateOptions(), message, Support.CreateMessage(Following));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Following}");
        await Assert.That(run.GetSkipped()).IsEqualTo($"{Failing}:{ApplicationMessageSkipReason.Undeliverable}");
    }

    /// <summary>A failing clock does not end the publications.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FailingRetryDelay_DoesNotEndThePublicationsAsync()
    {
        var timeProvider = new RecordingTimeProvider();
        timeProvider.FailNextTimer();
        using var run = new ScriptedRun();
        run.Transport.PublishHandler = (_, _) => run.Transport.PublishedMessages.Count == 1
            ? Task.FromException<MqttClientPublishResult>(ConnectionLoss)
            : Task.FromResult(Support.CreatePublishResult(MqttClientPublishReasonCode.Success));

        await run.PublishBothAsync(Support.CreateOptions(options => options.TimeProvider = timeProvider));

        await Assert.That(run.GetPublishedTopics()).IsEqualTo($"{Failing},{Failing},{Following}");
    }

    /// <summary>The details of a processed message show whether the server accepted it.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ProcessedMessage_IsSuccessfulOnlyWithAnAcceptedAnswerAsync()
    {
        var message = Support.CreateMessage(Failing);
        var accepted = Support.CreatePublishResult(MqttClientPublishReasonCode.NoMatchingSubscribers);
        var refused = Support.CreatePublishResult(MqttClientPublishReasonCode.QuotaExceeded);

        await Assert.That(new ApplicationMessageProcessedEventArgs(message, null, accepted).IsSuccess).IsTrue();
        await Assert.That(new ApplicationMessageProcessedEventArgs(message, null, refused).IsSuccess).IsFalse();
        await Assert.That(new ApplicationMessageProcessedEventArgs(message, null).IsSuccess).IsFalse();
        await Assert.That(new ApplicationMessageProcessedEventArgs(message, new InvalidOperationException(), accepted).IsSuccess).IsFalse();
    }

    /// <summary>The refusal describes the answer of the server.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task PublishRejectedException_DescribesTheRefusalAsync()
    {
        var cause = new InvalidOperationException("cause");
        var described = new MqttPublishRejectedException(Support.CreatePublishResult(MqttClientPublishReasonCode.NotAuthorized));
        var undescribed = new MqttPublishRejectedException(new MqttClientPublishResult(1, MqttClientPublishReasonCode.NotAuthorized, null, []));

        await Assert.That(described.Message).IsEqualTo("The broker refused the message: NotAuthorized (scripted reason).");
        await Assert.That(undescribed.Message).IsEqualTo("The broker refused the message: NotAuthorized.");
        await Assert.That(new MqttPublishRejectedException().PublishResult).IsNull();
        await Assert.That(new MqttPublishRejectedException("text").Message).IsEqualTo("text");
        await Assert.That(new MqttPublishRejectedException("text", cause).InnerException).IsSameReferenceAs(cause);
    }

    /// <summary>Fails for the first topic.</summary>
    /// <param name="args">The intercepted message.</param>
    /// <exception cref="InvalidOperationException">The message has the first topic.</exception>
    private static void FailForMessage(InterceptingPublishMessageEventArgs args)
    {
        if (args.ApplicationMessage.ApplicationMessage!.Topic == Failing)
        {
            throw new InvalidOperationException("scripted interceptor failure");
        }
    }

    /// <summary>Creates the answer to a publication. Only the first topic is refused.</summary>
    /// <param name="message">The message.</param>
    /// <param name="reasonCode">The answer for the first topic.</param>
    /// <returns>The answer.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttClientPublishResult CreateResult(MqttApplicationMessage message, MqttClientPublishReasonCode reasonCode) =>
        Support.CreatePublishResult(message.Topic == Failing ? reasonCode : MqttClientPublishReasonCode.Success);

    /// <summary>Creates a message with an expiry interval.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The message.</returns>
    private static ResilientMqttApplicationMessage CreateExpiringMessage(string topic)
    {
        var message = Support.CreateMessage(topic);
        message.ApplicationMessage!.MessageExpiryInterval = ExpiryInterval;
        return message;
    }

    /// <summary>Records the outcome of queued messages.</summary>
    private sealed class ScriptedRun : IDisposable
    {
        /// <summary>The skipped messages.</summary>
        private readonly ConcurrentQueue<ApplicationMessageSkippedEventArgs> _skipped = new();

        /// <summary>Initializes a new instance of the <see cref="ScriptedRun"/> class.</summary>
        internal ScriptedRun()
        {
            Client = Support.CreateClient(Transport);
            Client.ApplicationMessageProcessedEvent += (_, args) => Processed.Enqueue(args);
            Client.ApplicationMessageSkippedEvent += (_, args) => _skipped.Enqueue(args);
        }

        /// <summary>Gets the scripted transport.</summary>
        internal ScriptedMqttClient Transport { get; } = new();

        /// <summary>Gets the resilient client.</summary>
        internal IResilientMqttClient Client { get; }

        /// <summary>Gets the reported attempts.</summary>
        internal ConcurrentQueue<ApplicationMessageProcessedEventArgs> Processed { get; } = new();

        /// <inheritdoc/>
        public void Dispose()
        {
            Client.Dispose();
            Transport.Dispose();
        }

        /// <summary>Publishes the failing message and the message behind it.</summary>
        /// <param name="options">The client options.</param>
        /// <returns>A task that completes when the queue is empty and the client stopped.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Task PublishBothAsync(ResilientMqttClientOptions options) =>
            PublishAsync(options, Support.CreateMessage(Failing), Support.CreateMessage(Following));

        /// <summary>Publishes messages.</summary>
        /// <param name="options">The client options.</param>
        /// <param name="messages">The messages.</param>
        /// <returns>A task that completes when the queue is empty and the client stopped.</returns>
        internal async Task PublishAsync(ResilientMqttClientOptions options, params ResilientMqttApplicationMessage[] messages)
        {
            await Client.StartAsync(options);
            foreach (var message in messages)
            {
                await Client.EnqueueAsync(message);
            }

            await Support.WaitUntilAsync(() => Client.PendingApplicationMessagesCount == 0);
            await Client.StopAsync();
        }

        /// <summary>Gets the topics of the published messages.</summary>
        /// <returns>The topics in publication order.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal string GetPublishedTopics() => Support.GetPublishedTopics(Transport);

        /// <summary>Gets the topics and reasons of the skipped messages.</summary>
        /// <returns>The skipped messages in report order.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal string GetSkipped() =>
            string.Join(',', Array.ConvertAll(_skipped.ToArray(), static args => $"{args.ApplicationMessage.ApplicationMessage!.Topic}:{args.Reason}"));
    }
}
