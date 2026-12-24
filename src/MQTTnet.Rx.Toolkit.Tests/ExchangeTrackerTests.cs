// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Exchanges;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies that requests are paired with their answers.</summary>
public sealed class ExchangeTrackerTests
{
    /// <summary>The topic of the messages.</summary>
    private const string Topic = "plant/value";

    /// <summary>The packet identifier.</summary>
    private const ushort Id = 7;

    /// <summary>The name of a message that is delivered exactly once.</summary>
    private const string QoS2Name = "Message QoS 2";

    /// <summary>The time between two packets.</summary>
    private const string StepText = "1.0 ms";

    /// <summary>The state of an exchange with all answers.</summary>
    private const string Completed = "Completed";

    /// <summary>Checks the steps, the duration and the statistics of an acknowledged message.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task AcknowledgedMessageIsCompletedAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerReceives(CreatePublish(MqttQualityOfServiceLevel.AtMostOnce));
        script.BrokerReceives(new MqttAuthPacket { AuthenticationMethod = "SCRAM" });
        script.BrokerReceives(CreatePublish(MqttQualityOfServiceLevel.AtLeastOnce));
        script.BrokerSends(new MqttPubAckPacket { PacketIdentifier = Id });
        var report = script.Tracker.CreateReport(script.Now);
        var row = report.Rows[0];
        await Assert.That(report.Rows).Count().IsEqualTo(1);
        await Assert.That(row.Name).IsEqualTo("Message QoS 1");
        await Assert.That(row.DirectionText).IsEqualTo("To broker");
        await Assert.That(row.StateText).IsEqualTo(Completed);
        await Assert.That(row.Duration).IsEqualTo(ExchangeScript.Step);
        await Assert.That(row.FindingsText).IsEmpty();
        await Assert.That(row.Explanation).IsEqualTo("The broker accepted the request.");
        await Assert.That(row.Identifier).IsEqualTo("7");
        await Assert.That(row.Steps).IsEquivalentTo([new ExchangeStep("+0.0 ms", "PUBLISH from the client"), new ExchangeStep("+1.0 ms", "PUBACK from the broker, Success")]);
        await Assert.That(report.Open).IsEqualTo(0);
        await Assert.That(report.Summaries).IsEquivalentTo([new ExchangeSummary("Broker", "Message QoS 1 to broker", 1, 0, 0, 0, 0, 0, StepText, StepText, StepText)]);
    }

    /// <summary>Checks the four packets of a message that is delivered exactly once.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ExactlyOnceNeedsFourPacketsAsync()
    {
        const int steps = 4;
        using var script = new ExchangeScript();
        script.ObserveClient(MqttPacketFlowDirection.Inbound, CreatePublish(MqttQualityOfServiceLevel.ExactlyOnce));
        await Assert.That(Wait(script).StateText).IsEqualTo("Waiting for PUBREC");
        script.ObserveClient(MqttPacketFlowDirection.Outbound, new MqttPubRecPacket { PacketIdentifier = Id });
        await Assert.That(Wait(script).Explanation).IsEqualTo("The sender of the message has not sent PUBREL yet.");
        script.ObserveClient(MqttPacketFlowDirection.Inbound, new MqttPubRelPacket { PacketIdentifier = Id });
        await Assert.That(Wait(script).Explanation).IsEqualTo("The client has not sent PUBCOMP yet.");
        script.ObserveClient(MqttPacketFlowDirection.Outbound, new MqttPubCompPacket { PacketIdentifier = Id });
        var row = script.GetRows()[0];
        await Assert.That(row.StateText).IsEqualTo(Completed);
        await Assert.That(row.DirectionText).IsEqualTo("To client");
        await Assert.That(row.Steps).Count().IsEqualTo(steps);
        await Assert.That(row.IsOpen).IsFalse();
        await Assert.That(row.HasFindings).IsFalse();
    }

    /// <summary>Checks that equal packet identifiers of other clients and of the other direction belong to other exchanges.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task IdentifiersAreSeparateAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerReceives(CreatePublish(MqttQualityOfServiceLevel.AtLeastOnce));
        script.BrokerSends(CreatePublish(MqttQualityOfServiceLevel.AtLeastOnce));
        script.ObserveBroker(MqttPacketFlowDirection.Inbound, "sensor-2", CreatePublish(MqttQualityOfServiceLevel.AtLeastOnce));
        script.BrokerReceives(new MqttPubAckPacket { PacketIdentifier = Id });
        const int open = 2;
        var report = script.Tracker.CreateReport(script.Now);
        await Assert.That(report.Open).IsEqualTo(open);
        await Assert.That(report.Rows[0].DirectionText).IsEqualTo("To client");
        await Assert.That(report.Rows[0].Findings).IsEqualTo(ExchangeFindings.None);
    }

    /// <summary>Checks that a missing answer is listed after a moment and becomes slow after the limit.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingAnswerBecomesSlowAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerReceives(new MqttPingReqPacket());
        await Assert.That(script.GetRows()).IsEmpty();
        await Assert.That(script.Tracker.CreateReport(script.Now).Open).IsEqualTo(1);
        var row = Wait(script);
        await Assert.That(row.IsOpen).IsTrue();
        await Assert.That(row.HasFindings).IsFalse();
        await Assert.That(row.Explanation).IsEqualTo("The broker has not sent PINGRESP yet.");
        script.Tracker.SetSlowLimit(ExchangeScript.Step);
        row = Wait(script);
        await Assert.That(row.Findings).IsEqualTo(ExchangeFindings.Slow);
        await Assert.That(row.Explanation).EndsWith("It takes longer than the limit of 1.0 ms.");
        script.BrokerSends(new MqttPingRespPacket());
        var report = script.Tracker.CreateReport(script.Now);
        await Assert.That(report.Rows[0].StateText).IsEqualTo(Completed);
        await Assert.That(report.Summaries[0].Slow).IsEqualTo(1);
        await Assert.That(report.Summaries[0].Open).IsEqualTo(0);
    }

    /// <summary>Checks that repeated packets are counted and that the lists of an exchange are bounded.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RepeatedPacketsAreDuplicatesAsync()
    {
        const int repeats = 30;
        const int steps = 20;
        using var script = new ExchangeScript();
        var publish = CreatePublish(MqttQualityOfServiceLevel.ExactlyOnce);
        script.BrokerReceives(publish);
        publish.Dup = true;
        for (var index = 0; index < repeats; index++)
        {
            script.BrokerReceives(publish);
        }

        script.BrokerSends(new MqttPubRecPacket { PacketIdentifier = Id });
        script.BrokerSends(new MqttPubRecPacket { PacketIdentifier = Id });
        var row = Wait(script);
        await Assert.That(row.StateText).IsEqualTo("Waiting for PUBREL");
        await Assert.That(row.Findings).IsEqualTo(ExchangeFindings.Duplicate);
        await Assert.That(row.FindingsText).IsEqualTo("Duplicate (31 repeats)");
        await Assert.That(row.Steps).Count().IsEqualTo(steps);
        await Assert.That(row.Steps[1].Text).IsEqualTo("PUBLISH with the DUP flag from the client");
        await Assert.That(row.Explanation).Contains("PUBLISH was sent although PUBREC was expected.");
        await Assert.That(row.Explanation).Contains("PUBREC was sent although PUBREL was expected.");
        await Assert.That(script.Tracker.CreateReport(script.Now).Summaries[0].Repeated).IsEqualTo(1);
    }

    /// <summary>Checks that a message with the DUP flag is a finding even when its first copy was not observed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RepetitionWithoutFirstCopyIsFoundAsync()
    {
        using var script = new ExchangeScript();
        var publish = CreatePublish(MqttQualityOfServiceLevel.AtLeastOnce);
        publish.Dup = true;
        script.BrokerSends(publish);
        script.BrokerReceives(new MqttPubAckPacket { PacketIdentifier = Id });
        var row = script.GetRows()[0];
        await Assert.That(row.FindingsText).IsEqualTo(nameof(ExchangeFindings.Duplicate));
        await Assert.That(row.Explanation).StartsWith("The DUP flag shows");
        await Assert.That(row.StateText).IsEqualTo(Completed);
    }

    /// <summary>Checks that a failure code ends the exchange with an explanation, also before the last packet.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailureCodeRefusesExchangeAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerReceives(CreatePublish(MqttQualityOfServiceLevel.ExactlyOnce));
        script.BrokerSends(new MqttPubRecPacket { PacketIdentifier = Id, ReasonCode = MqttPubRecReasonCode.NotAuthorized });
        var report = script.Tracker.CreateReport(script.Now);
        await Assert.That(report.Rows[0].StateText).IsEqualTo("NotAuthorized");
        await Assert.That(report.Rows[0].Findings).IsEqualTo(ExchangeFindings.Refused);
        await Assert.That(report.Rows[0].Explanation).StartsWith("PUBREC reports a failure. NotAuthorized (0x87): ");
        await Assert.That(report.Open).IsEqualTo(0);
        await Assert.That(report.Summaries[0].Refused).IsEqualTo(1);
        await Assert.That(report.Summaries[0].Answered).IsEqualTo(1);
    }

    /// <summary>Checks that answers without a request are listed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task AnswersWithoutRequestAreListedAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerSends(new MqttConnAckPacket());
        script.BrokerSends(new MqttPubAckPacket { PacketIdentifier = Id });
        script.BrokerSends(new MqttPubRecPacket { PacketIdentifier = Id });
        script.BrokerSends(new MqttPubCompPacket { PacketIdentifier = Id });
        script.BrokerSends(new MqttSubAckPacket { PacketIdentifier = Id, ReasonCodes = [MqttSubscribeReasonCode.GrantedQoS0] });
        script.BrokerSends(new MqttUnsubAckPacket { PacketIdentifier = Id, ReasonCodes = [MqttUnsubscribeReasonCode.Success] });
        script.BrokerSends(new MqttPingRespPacket());
        List<string> names = [];
        var report = script.Tracker.CreateReport(script.Now);
        foreach (var row in report.Rows)
        {
            await Assert.That(row.StateText).IsEqualTo("No request");
            await Assert.That(row.FindingsText).IsEqualTo(nameof(ExchangeFindings.Incomplete));
            await Assert.That(row.DirectionText).IsEqualTo("To broker");
            names.Add(row.Name);
        }

        await Assert.That(names).IsEquivalentTo(["Keep alive", "Unsubscribe", "Subscribe", QoS2Name, QoS2Name, "Message QoS 1", "Connect"]);
        await Assert.That(report.Summaries[0].Incomplete).IsEqualTo(1);
        await Assert.That(report.Summaries[0].Answered).IsEqualTo(0);
    }

    /// <summary>Checks that a message of an earlier connection is followed from its release.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ReleaseContinuesEarlierSessionAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerReceives(new MqttPubRelPacket { PacketIdentifier = Id });
        await Assert.That(Wait(script).StateText).IsEqualTo("Waiting for PUBCOMP");
        script.BrokerSends(new MqttPubCompPacket { PacketIdentifier = Id });
        await Assert.That(script.GetRows()[0].Name).IsEqualTo(QoS2Name);
        await Assert.That(script.GetRows()[0].HasFindings).IsFalse();
    }

    /// <summary>Checks that refused and limited topic filters are named.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SubscriptionAnswerIsComparedAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerReceives(new MqttSubscribePacket
        {
            PacketIdentifier = Id,
            TopicFilters =
            [
                new() { Topic = "a", QualityOfServiceLevel = MqttQualityOfServiceLevel.ExactlyOnce },
                new() { Topic = "b" },
                new() { Topic = "c" },
                new() { Topic = "d" },
            ],
        });
        await Assert.That(Wait(script).StateText).IsEqualTo("Waiting for SUBACK");
        script.BrokerSends(new MqttSubAckPacket
        {
            PacketIdentifier = Id,
            ReasonCodes = [MqttSubscribeReasonCode.GrantedQoS1, MqttSubscribeReasonCode.TopicFilterInvalid, MqttSubscribeReasonCode.GrantedQoS0],
        });
        var row = script.GetRows()[0];
        await Assert.That(row.Findings).IsEqualTo(ExchangeFindings.Refused | ExchangeFindings.Downgraded);
        await Assert.That(row.Explanation).Contains("a: QoS 2 was requested, but the broker grants only QoS 1.");
        await Assert.That(row.Explanation).Contains("b: refused with TopicFilterInvalid.");
        await Assert.That(row.Explanation).DoesNotContain("c: ").And.DoesNotContain("d: ");
        await Assert.That(row.First.Topic).IsEqualTo("a, b, c, d");
    }

    /// <summary>Checks that a subscription is completed when its content was too large to be kept.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LargeSubscriptionIsCompletedAsync()
    {
        using var script = new ExchangeScript();
        List<MqttTopicFilter> filters = [];
        List<MqttSubscribeReasonCode> codes = [];
        const int half = Packets.PacketEntry.MaximumBytes >> 1;
        for (var index = 0; index < half; index++)
        {
            filters.Add(new() { Topic = index.ToString(CultureInfo.InvariantCulture) });
            codes.Add(MqttSubscribeReasonCode.GrantedQoS0);
        }

        script.BrokerReceives(new MqttSubscribePacket { PacketIdentifier = Id, TopicFilters = filters });
        script.BrokerSends(new MqttSubAckPacket { PacketIdentifier = Id, ReasonCodes = codes });
        await Assert.That(script.GetRows()[0].StateText).IsEqualTo(Completed);
        script.BrokerReceives(new MqttSubscribePacket { PacketIdentifier = Id, TopicFilters = [filters[0]] });
        script.BrokerSends(new MqttSubAckPacket { PacketIdentifier = Id, ReasonCodes = [.. codes, .. codes, .. codes] });
        await Assert.That(script.GetRows()[0].StateText).IsEqualTo(Completed);
    }

    /// <summary>Checks that the end of a connection interrupts only its own exchanges.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisconnectInterruptsExchangesAsync()
    {
        const string other = "sensor-2";
        using var script = new ExchangeScript();
        script.BrokerReceives(CreatePublish(MqttQualityOfServiceLevel.AtLeastOnce));
        script.BrokerReceives(new MqttUnsubscribePacket { PacketIdentifier = Id, TopicFilters = [Topic] });
        script.ObserveBroker(MqttPacketFlowDirection.Inbound, other, new MqttPingReqPacket());
        script.ObserveClient(MqttPacketFlowDirection.Outbound, new MqttPingReqPacket());
        script.BrokerSends(new MqttDisconnectPacket { ReasonCode = MqttDisconnectReasonCode.ServerShuttingDown });
        const int open = 2;
        var report = script.Tracker.CreateReport(script.Now);
        await Assert.That(report.Open).IsEqualTo(open);
        await Assert.That(report.Rows[0].Name).IsEqualTo("Disconnect");
        await Assert.That(report.Rows[0].StateText).IsEqualTo("ServerShuttingDown");
        await Assert.That(report.Rows[1].StateText).IsEqualTo("Interrupted");
        await Assert.That(report.Rows[1].Explanation).IsEqualTo("The connection ended before UNSUBACK was sent.");
        await Assert.That(report.Rows[^1].Explanation).Contains("PUBACK").And.Contains("only when the session continues");
        script.Tracker.Interrupt(MessageOrigin.Broker, null, script.Now);
        script.ObserveClient(MqttPacketFlowDirection.Outbound, new MqttDisconnectPacket());
        await Assert.That(script.Tracker.CreateReport(script.Now).Open).IsEqualTo(0);
    }

    /// <summary>Checks that a new connection interrupts the old one, and that its own request stays open when the old one ends.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task TakeoverKeepsNewRequestAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerReceives(new MqttPingReqPacket());
        script.BrokerReceives(new MqttConnectPacket { ClientId = PacketFactory.ClientId });
        script.Tracker.Interrupt(MessageOrigin.Broker, PacketFactory.ClientId, script.Now);
        await Assert.That(script.GetRows()[0].StateText).IsEqualTo("Interrupted");
        await Assert.That(Wait(script).StateText).IsEqualTo("Waiting for CONNACK");
        script.BrokerSends(new MqttConnAckPacket());
        await Assert.That(script.GetRows()[0].StateText).IsEqualTo(Completed);
    }

    /// <summary>Checks that the number of followed and of kept exchanges is limited.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task NumbersAreLimitedAsync()
    {
        using var script = new ExchangeScript();
        for (var index = 1; index <= ExchangeTracker.MaximumOpen + 1; index++)
        {
            script.BrokerSends(PacketFactory.CreatePublish(Topic, MqttQualityOfServiceLevel.AtLeastOnce, (ushort)index));
        }

        var report = script.Tracker.CreateReport(script.Now);
        await Assert.That(report.Open).IsEqualTo(ExchangeTracker.MaximumOpen);
        await Assert.That(report.Ignored).IsEqualTo(1);
        await Assert.That(report.Rows).Count().IsEqualTo(ExchangeHistory.ListedOpen);
        await Assert.That(report.Rows[^1].Identifier).IsEqualTo("1");
        script.Tracker.Clear();
        report = script.Tracker.CreateReport(script.Now);
        await Assert.That(report.Ignored).IsEqualTo(0);
        await Assert.That(report.Summaries[0].Open).IsEqualTo(ExchangeTracker.MaximumOpen);
        script.Tracker.Interrupt(MessageOrigin.Broker, PacketFactory.ClientId, script.Now);
        report = script.Tracker.CreateReport(script.Now);
        await Assert.That(report.Removed).IsEqualTo(ExchangeTracker.MaximumOpen - ExchangeHistory.FindingCapacity);
        script.Tracker.Clear();
        for (var index = 0; index <= ExchangeHistory.NormalCapacity; index++)
        {
            script.BrokerReceives(new MqttPingReqPacket());
            script.BrokerSends(new MqttPingRespPacket());
        }

        report = script.Tracker.CreateReport(script.Now);
        await Assert.That(report.Rows).Count().IsEqualTo(ExchangeHistory.NormalCapacity);
        await Assert.That(report.Removed).IsEqualTo(0);
        await Assert.That(report.Summaries[0].Answered).IsEqualTo(ExchangeHistory.NormalCapacity + 1);
    }

    /// <summary>Checks that a clock that is set back gives no negative durations.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DurationIsNeverNegativeAsync()
    {
        using var script = new ExchangeScript();
        script.BrokerReceives(new MqttPingReqPacket());
        script.Now = DateTimeOffset.UnixEpoch - ExchangeScript.Step;
        script.BrokerSends(new MqttPingRespPacket());
        await Assert.That(script.GetRows()[0].Duration).IsEqualTo(TimeSpan.Zero);
    }

    /// <summary>Creates a message.</summary>
    /// <param name="qualityOfService">The quality of service.</param>
    /// <returns>The packet.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttPublishPacket CreatePublish(MqttQualityOfServiceLevel qualityOfService) => PacketFactory.CreatePublish(Topic, qualityOfService, Id);

    /// <summary>Waits until open exchanges are listed.</summary>
    /// <param name="script">The script.</param>
    /// <returns>The newest exchange.</returns>
    private static ExchangeRow Wait(ExchangeScript script)
    {
        const int delay = 300;
        script.Now += delay * ExchangeScript.Step;
        return script.GetRows()[0];
    }
}
