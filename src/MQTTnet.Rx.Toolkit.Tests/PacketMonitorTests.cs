// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Toolkit.Packets;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the packet monitor without a window.</summary>
public sealed class PacketMonitorTests
{
    /// <summary>The topic of the messages.</summary>
    private const string Topic = "plant/value";

    /// <summary>The source of export entries in the log.</summary>
    private const string ExportSource = "Export";

    /// <summary>Checks that packets are shown in batches, newest first, and that a pause only stops the display.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PauseKeepsRecordingAsync()
    {
        const int all = 3;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Packets;
        await Assert.That(model.Summary).IsEqualTo("0 of 0 packets shown.");
        Receive(host, clock, new MqttPingReqPacket());
        await Assert.That(model.Packets).IsEmpty();
        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        await Assert.That(model.Packets).Count().IsEqualTo(1);
        model.IsPaused = true;
        Receive(host, clock, new MqttPingRespPacket());
        Receive(host, clock, CreatePublish(Topic));
        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        await Assert.That(model.Packets).Count().IsEqualTo(1);
        await Assert.That(model.Summary).IsEqualTo("1 of 1 packets shown. Paused, 2 new packets are waiting.");
        model.IsPaused = false;
        await Assert.That(model.Packets).Count().IsEqualTo(all);
        await Assert.That(model.Packets[0].Topic).IsEqualTo(Topic);
        await Assert.That(model.Summary).IsEqualTo("3 of 3 packets shown.");
    }

    /// <summary>Checks that the table is bounded and tells how many packets are missing.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OldPacketsAreRemovedAsync()
    {
        const int excess = 2;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Packets;
        for (var index = 0; index < PacketMonitorViewModel.Capacity + excess; index++)
        {
            Receive(host, clock, new MqttPingReqPacket());
        }

        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        await Assert.That(model.Packets).Count().IsEqualTo(PacketMonitorViewModel.Capacity);
        await Assert.That(model.Summary).EndsWith("2 older packets were removed.");
        Receive(host, clock, CreatePublish(Topic));
        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        await Assert.That(model.Packets).Count().IsEqualTo(PacketMonitorViewModel.Capacity);
        await Assert.That(model.Packets[0].Topic).IsEqualTo(Topic);
        await Assert.That(model.Summary).EndsWith("3 older packets were removed.");
        await model.ClearCommand.Execute().FirstAsync();
        await Assert.That(model.Packets).IsEmpty();
        await Assert.That(model.Summary).IsEqualTo("0 of 0 packets shown.");
    }

    /// <summary>Checks that a filter hides packets without removing them, also when the table is full.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FilterHidesPacketsAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Packets;
        model.SelectedGroup = model.Groups[^1];
        Receive(host, clock, CreatePublish(Topic));
        Receive(host, clock, new MqttPingReqPacket());
        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        await Assert.That(model.Packets).Count().IsEqualTo(1);
        await Assert.That(model.Summary).IsEqualTo("1 of 2 packets shown.");
        for (var index = 0; index < PacketMonitorViewModel.Capacity; index++)
        {
            Receive(host, clock, CreatePublish(Topic));
        }

        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        await Assert.That(model.Packets).IsEmpty();
        Receive(host, clock, CreatePublish(Topic));
        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        await Assert.That(model.Packets).IsEmpty();
        model.SelectedGroup = null;
        model.SelectedOrigin = null;
        await Assert.That(model.Packets).Count().IsEqualTo(PacketMonitorViewModel.Capacity);
        model.IsFailureRequired = true;
        await Assert.That(model.Packets).IsEmpty();
        await Assert.That(model.Groups[0].ToString()).IsEqualTo("All packets");
    }

    /// <summary>Checks that the selected packet is described.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SelectedPacketIsDescribedAsync()
    {
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        var model = host.Model.Packets;
        var publish = CreatePublish(Topic);
        publish.Payload = new("42"u8.ToArray());
        Receive(host, clock, publish);
        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        model.SelectedPacket = model.Packets[0];
        await Assert.That(model.Fields).Contains(new PacketField(nameof(Topic), Topic));
        await Assert.That(model.PayloadText).IsEqualTo("42");
        await Assert.That(model.HexView).StartsWith("0000  34 32 ");
        model.SelectedPacket = null;
        await Assert.That(model.Fields).IsEmpty();
        await Assert.That(model.PayloadText).IsEmpty();
        await Assert.That(model.HexView).IsEmpty();
    }

    /// <summary>Checks that the shown packets are exported from the oldest to the newest.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ShownPacketsAreExportedAsync()
    {
        const int lines = 4;
        const int second = 2;
        var clock = new ManualTimeProvider();
        await using var host = new ToolkitModelHost(clock);
        using var storage = new FakeStorage();
        Receive(host, clock, new MqttPubAckPacket { PacketIdentifier = 1, ReasonCode = MqttPubAckReasonCode.NotAuthorized });
        Receive(host, clock, new MqttPingReqPacket());
        clock.Advance(PacketMonitorViewModel.RefreshInterval);
        await host.Model.Packets.ExportCommand.Execute(storage.Provider).FirstAsync();
        var text = storage.Text.Split("\r\n");
        await Assert.That(text).Count().IsEqualTo(lines);
        await Assert.That(text[0]).StartsWith("\uFEFFTime,Source,Direction,Client,Packet,");
        await Assert.That(text[1]).Contains("PUBACK,1,").And.Contains("NotAuthorized,yes,");
        await Assert.That(text[second]).Contains("PINGREQ,,");
        await Assert.That(storage.Options!.SuggestedFileName).StartsWith("mqtt-packets-20260101-");
        await Assert.That(host.FindLog(ExportSource)[0]).IsEqualTo($"The packets were written to {FakeStorage.FileName}.");
        storage.IsCancelled = true;
        await host.Model.Packets.ExportCommand.Execute(storage.Provider).FirstAsync();
        await Assert.That(host.FindLog(ExportSource)).Count().IsEqualTo(1);
    }

    /// <summary>Checks that a failed export is reported in the log.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailedExportIsReportedAsync()
    {
        await using var host = new ToolkitModelHost();
        await host.Model.Packets.ExportCommand.Execute(NSubstitute.Substitute.For<Avalonia.Platform.Storage.IStorageProvider>()).FirstAsync();
        await Assert.That(host.FindLog(ExportSource)[0]).Contains("no dialog");
    }

    /// <summary>Creates a message packet without an identifier.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The packet.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static MqttPublishPacket CreatePublish(string topic) => PacketFactory.CreatePublish(topic, MqttQualityOfServiceLevel.AtMostOnce, 0);

    /// <summary>Lets the broker receive a packet.</summary>
    /// <param name="host">The tested window model.</param>
    /// <param name="clock">The clock of the model.</param>
    /// <param name="packet">The packet.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Receive(ToolkitModelHost host, ManualTimeProvider clock, MqttPacket packet) =>
        host.Session.Outputs.BrokerPackets.OnNext(new(clock.GetLocalNow(), MqttPacketFlowDirection.Inbound, PacketFactory.ClientId, packet));
}
