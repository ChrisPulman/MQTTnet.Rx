// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Diagnostics.Logger;
using MQTTnet.Rx.Client.Tests.Helpers;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the observable MQTTnet log.</summary>
public sealed class MqttNetLoggerTests
{
    /// <summary>The source of the sample log messages.</summary>
    private const string Source = "sample";

    /// <summary>The number of messages written by each thread in the concurrency test.</summary>
    private const int ConcurrentMessages = 200;

    /// <summary>The longest wait for a result.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies the logger is attached only while it is observed.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LogMessagesFollowsSubscriptionAsync(bool asynchronous)
    {
        var logger = new MqttNetEventLogger("log");
        var messages = new List<MqttNetLogMessage>();
        await Assert.That(logger.IsEnabled).IsFalse();
        using (var subscription = (asynchronous ? logger.ObserveLogMessages().ToObservable() : logger.LogMessages()).Subscribe(messages.Add))
        {
            await Assert.That(logger.IsEnabled).IsTrue();
            logger.Publish(MqttNetLogLevel.Verbose, Source, "value {0}", [1], null);
        }

        await Assert.That(logger.IsEnabled).IsFalse();
        await Assert.That(messages.Count).IsEqualTo(1);
        await Assert.That(messages[0].Message).IsEqualTo("value 1");
        await Assert.That(messages[0].Source).IsEqualTo(Source);
        await Assert.That(messages[0].LogId).IsEqualTo("log");
    }

    /// <summary>Verifies messages below the requested level are left out.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LogMessagesFiltersByLevelAsync(bool asynchronous)
    {
        var logger = new MqttNetEventLogger();
        var levels = new List<MqttNetLogLevel>();
        using var subscription = (asynchronous
            ? logger.ObserveLogMessages(MqttNetLogLevel.Warning).ToObservable()
            : logger.LogMessages(MqttNetLogLevel.Warning)).Subscribe(message => levels.Add(message.Level));
        foreach (var level in Enum.GetValues<MqttNetLogLevel>())
        {
            logger.Publish(level, Source, "text", null, null);
        }

        await Assert.That(string.Join(',', levels)).IsEqualTo("Warning,Error");
    }

    /// <summary>Verifies messages of several threads are delivered one at a time.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task LogMessagesSerializesThreadsAsync()
    {
        var logger = new MqttNetEventLogger();
        var active = 0;
        var overlaps = 0;
        var received = 0;
        void Count()
        {
            overlaps += Interlocked.Increment(ref active) - 1;
            received++;
            _ = Interlocked.Decrement(ref active);
        }

        using var subscription = logger.LogMessages().Subscribe(_ => Count());
        void Write()
        {
            for (var index = 0; index < ConcurrentMessages; index++)
            {
                logger.Publish(MqttNetLogLevel.Info, Source, "text", null, null);
            }
        }

        await Task.WhenAll(Task.Run(Write), Task.Run(Write)).WaitAsync(Timeout);

        await Assert.That(overlaps).IsEqualTo(0);
        await Assert.That(received).IsEqualTo(ConcurrentMessages + ConcurrentMessages);
    }

    /// <summary>Verifies a resilient client writes its connection failures to the logger.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ResilientClientWritesToLoggerAsync(bool asynchronous)
    {
        var logger = new MqttNetEventLogger();
        var clients = asynchronous
            ? TestClientCreate.ResilientMqttClientSignal(logger).ToObservable()
            : TestClientCreate.ResilientMqttClient(logger);
        var sources = new List<string>();
        var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var log = logger.LogMessages().Subscribe(message =>
        {
            sources.Add(message.Source);
            if (sources.Contains("MqttClient") && sources.Contains("ResilientMqttClient"))
            {
                _ = complete.TrySetResult();
            }
        });
        await using var broker = await LiveMqttBroker.StartAsync();
        using var subscription = clients.WithResilientClientOptions(options => options
            .WithClientOptions(client => client.WithTcpServer("127.0.0.1", broker.Port))).Subscribe();

        await complete.Task.WaitAsync(Timeout);
        await Assert.That(complete.Task.IsCompletedSuccessfully).IsTrue();
    }

    /// <summary>Verifies missing arguments are rejected.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectsMissingLoggerAsync()
    {
        await Assert.That(static () => ((MqttNetEventLogger)null!).LogMessages()).Throws<ArgumentNullException>();
        await Assert.That(static () => TestClientCreate.ResilientMqttClient(null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => TestClientCreate.ResilientMqttClientSignal(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Verifies the log event is the only event of the MQTTnet logger.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task EveryLoggerEventHasObservableAsync()
    {
        var names = Array.ConvertAll(typeof(MqttNetEventLogger).GetEvents(), static item => item.Name);

        await Assert.That(string.Join(',', names)).IsEqualTo(nameof(MqttNetEventLogger.LogMessagePublished));
    }
}
