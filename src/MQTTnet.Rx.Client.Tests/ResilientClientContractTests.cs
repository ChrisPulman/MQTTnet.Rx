// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Client.Tests.Helpers;
using Support = MQTTnet.Rx.Client.Tests.Helpers.ResilientClientTestSupport;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the default members of the resilient client interface and the completeness of its option builder.</summary>
public sealed class ResilientClientContractTests
{
    /// <summary>The prefix of the builder methods.</summary>
    private const string BuilderPrefix = "With";

    /// <summary>The topic of every request.</summary>
    private const string Topic = "contract";

    /// <summary>The largest number of attempts in the option test.</summary>
    private const int Attempts = 4;

    /// <summary>Every resilient option has a builder method that sets it.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EveryOption_HasABuilderMethodAsync()
    {
        Dictionary<string, string> names = new(StringComparer.Ordinal)
        {
            [nameof(ResilientMqttClientOptions.ShouldRetryPublish)] = "WithPublishRetryPolicy",
            [nameof(ResilientMqttClientOptions.ServerRedirectHandler)] = "WithServerRedirect",
        };
        HashSet<string> methods = [.. Array.ConvertAll(typeof(ResilientMqttClientOptionsBuilder).GetMethods(), static method => method.Name)];
        List<string> missing = [];
        foreach (var property in typeof(ResilientMqttClientOptions).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var name = names.GetValueOrDefault(property.Name, $"{BuilderPrefix}{property.Name}");
            if (!methods.Contains(name))
            {
                missing.Add(name);
            }
        }

        await Assert.That(string.Join(',', missing)).IsEqualTo(string.Empty);
    }

    /// <summary>The builder methods set the options that they name.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task BuilderMethods_SetTheirOptionsAsync()
    {
        var delay = TimeSpan.FromSeconds(Attempts);
        var policy = MqttReconnectPolicy.Fixed(delay, Attempts);
        var timeProvider = new RecordingTimeProvider();
        Func<MqttClientPublishResult, bool> shouldRetry = static _ => true;
        Func<MqttServerRedirect, MqttClientOptions, MqttClientOptions?> follow = static (_, _) => null;

        var options = new ResilientMqttClientOptionsBuilder()
            .WithClientOptions(static client => client.WithTcpServer("scripted-broker"))
            .WithConnectionCheckInterval(delay)
            .WithReconnectPolicy(policy)
            .WithPublishRetryDelay(delay)
            .WithMaxPublishAttempts(Attempts)
            .WithPublishRetryPolicy(shouldRetry)
            .WithServerRedirect(follow)
            .WithTimeProvider(timeProvider)
            .Build();

        await Assert.That(options.ConnectionCheckInterval).IsEqualTo(delay);
        await Assert.That(options.ReconnectPolicy).IsSameReferenceAs(policy);
        await Assert.That(options.PublishRetryDelay).IsEqualTo(delay);
        await Assert.That(options.MaxPublishAttempts).IsEqualTo(Attempts);
        await Assert.That(options.ShouldRetryPublish).IsSameReferenceAs(shouldRetry);
        await Assert.That(options.ServerRedirectHandler).IsSameReferenceAs(follow);
        await Assert.That(options.TimeProvider).IsSameReferenceAs(timeProvider);
        await Assert.That(static () => new ResilientMqttClientOptionsBuilder().WithTimeProvider(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>An implementation without the newer members keeps working through the default ones.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DefaultMembers_UseTheOriginalOperationsAsync()
    {
        using var implementation = new MockResilientMqttClient();
        IResilientMqttClient client = implementation;
        var message = new MqttApplicationMessage { Topic = Topic };
        var token = CancellationToken.None;

        await client.StartAsync(Support.CreateOptions(), token);
        await Assert.That(client.IsStarted).IsTrue();
        await client.PingAsync();
        await client.EnqueueAsync(message, token);
        await client.EnqueueAsync(new ResilientMqttApplicationMessage { ApplicationMessage = message }, token);
        await client.SubscribeAsync([new() { Topic = Topic }], token);
        await client.SubscribeAsync(new MqttClientSubscribeOptions { UserProperties = [] });
        await client.UnsubscribeAsync([Topic], token);
        await client.UnsubscribeAsync(new MqttClientUnsubscribeOptions { UserProperties = [] });
        client.PendingApplicationMessagesCountChangedEvent += IgnoreCount;
        client.PendingApplicationMessagesCountChangedEvent -= IgnoreCount;
        await client.StopAsync(true, token);

        await Assert.That(client.IsStarted).IsFalse();
    }

    /// <summary>The default members observe their cancellation token.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DefaultMembers_ObserveTheirTokenAsync()
    {
        using var implementation = new MockResilientMqttClient();
        IResilientMqttClient client = implementation;
        var message = new MqttApplicationMessage { Topic = Topic };
        var canceled = new CancellationToken(true);
        Func<Task>[] operations =
        [
            () => client.StartAsync(Support.CreateOptions(), canceled),
            () => client.EnqueueAsync(message, canceled),
            () => client.EnqueueAsync(new ResilientMqttApplicationMessage { ApplicationMessage = message }, canceled),
            () => client.SubscribeAsync([new() { Topic = Topic }], canceled),
            () => client.UnsubscribeAsync([Topic], canceled),
        ];

        foreach (var operation in operations)
        {
            await Assert.That(operation).Throws<OperationCanceledException>();
        }

        await Assert.That(client.IsStarted).IsFalse();
    }

    /// <summary>The default members report the features that an implementation does not have.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DefaultMembers_RejectUnsupportedFeaturesAsync()
    {
        using var implementation = new MockResilientMqttClient();
        IResilientMqttClient client = implementation;
        List<Packets.MqttUserProperty> properties = [new("name", ReadOnlyMemory<byte>.Empty)];
        Func<Task>[] operations =
        [
            () => client.StopAsync(new MqttClientDisconnectOptions()),
            () => client.SubscribeAsync(new MqttClientSubscribeOptions { SubscriptionIdentifier = 1 }),
            () => client.SubscribeAsync(new MqttClientSubscribeOptions { UserProperties = properties }),
            () => client.UnsubscribeAsync(new MqttClientUnsubscribeOptions { UserProperties = properties }),
        ];

        foreach (var operation in operations)
        {
            await Assert.That(operation).Throws<NotSupportedException>();
        }

        await Assert.That(() => client.InterceptingPublishMessageEvent += IgnoreMessage).Throws<NotSupportedException>();
        await Assert.That(() => client.RegisterInterceptingPublishMessageHandler(static (_, _) => ValueTask.CompletedTask)).Throws<NotSupportedException>();
        client.InterceptingPublishMessageEvent -= IgnoreMessage;
    }

    /// <summary>Ignores a count notification.</summary>
    /// <param name="sender">The event source.</param>
    /// <param name="args">The event arguments.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void IgnoreCount(object? sender, EventArgs args) => GC.KeepAlive(args);

    /// <summary>Ignores an intercepted message.</summary>
    /// <param name="sender">The event source.</param>
    /// <param name="args">The event arguments.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void IgnoreMessage(object? sender, InterceptingPublishMessageEventArgs args) => GC.KeepAlive(args);
}
