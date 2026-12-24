// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Devices;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests.Devices;

/// <summary>Verifies the recognition of Sparkplug B edge nodes, devices and host applications.</summary>
public sealed class SparkplugTests
{
    /// <summary>The key of the edge node.</summary>
    private const string NodeKey = "Sparkplug B plant/line1";

    /// <summary>The key of the device.</summary>
    private const string DeviceKey = "Sparkplug B plant/line1/pump";

    /// <summary>The first birth of the edge node.</summary>
    private const string FirstBirth = "NBIRTH 1 0";

    /// <summary>The second birth of the edge node.</summary>
    private const string SecondBirth = "NBIRTH 2 0";

    /// <summary>The topic of the last will.</summary>
    private const string DeathTopic = "spBv1.0/plant/NDEATH/line1";

    /// <summary>The name of the metric.</summary>
    private const string Speed = "Speed";

    /// <summary>The field of a whole number.</summary>
    private const int IntField = 10;

    /// <summary>The field of a long whole number.</summary>
    private const int LongField = 11;

    /// <summary>The data type of a signed number.</summary>
    private const int Int32 = 3;

    /// <summary>The data type of a long number.</summary>
    private const int UInt64 = 8;

    /// <summary>Checks a complete session with births, data and deaths.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SessionIsFollowedAsync()
    {
        const ulong minusFive = 0xFFFFFFFB;
        var feed = new DeviceFeed();
        Send(feed, FirstBirth, static payload => AddSession(payload, 1));
        Send(feed, "DBIRTH 1 1", static payload => payload.Metric(Speed, 1, Int32, static metric => metric.Number(IntField, 1)));
        await Assert.That(feed.Devices[NodeKey]).IsEqualTo(new("plant/line1", "Sparkplug B", DeviceStatus.Online, "Edge node", 1, DateTimeOffset.UnixEpoch, string.Empty));
        await Assert.That(feed.Devices[DeviceKey].Model).IsEqualTo("Device");
        await Assert.That(feed.Find(DeviceKey, Speed)!.Topic).IsEqualTo("spBv1.0/plant/DDATA/line1/pump");
        await Assert.That(feed.Find(NodeKey, "bdSeq")!.Topic).IsEqualTo("spBv1.0/plant/NDATA/line1");
        Send(feed, "DDATA 2 2", static payload => payload.Metric(string.Empty, 1, 0, static metric => metric.Number(IntField, minusFive)));
        await Assert.That(feed.Find(DeviceKey, Speed)).IsEqualTo(new(Speed, Speed, "Int32", string.Empty, "spBv1.0/plant/DDATA/line1/pump", "-5"));
        Send(feed, "DDEATH 3 3", static _ => { });
        await Assert.That(feed.Devices[DeviceKey].Status).IsEqualTo(DeviceStatus.Offline);
        Send(feed, "DBIRTH 4 4", static _ => { });
        await Assert.That(feed.Devices[DeviceKey].Status).IsEqualTo(DeviceStatus.Online);
        await Assert.That(feed.Devices[DeviceKey].EntityCount).IsEqualTo(0);

        feed.Send(DeathTopic, AddSession(new(), 0).ToArray(), false);
        await Assert.That(feed.Devices[NodeKey].Status).IsEqualTo(DeviceStatus.Online);
        await Assert.That(feed.Devices[NodeKey].Note).IsEqualTo("A last will of an earlier session was ignored.");
        feed.Send(DeathTopic, AddSession(new(), 1).ToArray(), false);
        await Assert.That(feed.Devices[NodeKey].Status).IsEqualTo(DeviceStatus.Offline);
        await Assert.That(feed.Devices[DeviceKey].Status).IsEqualTo(DeviceStatus.Offline);
        Send(feed, SecondBirth, static payload => AddSession(payload, UInt64));
        await Assert.That(feed.Devices[NodeKey].Status).IsEqualTo(DeviceStatus.Online);
        await Assert.That(feed.Devices[DeviceKey].Status).IsEqualTo(DeviceStatus.Unknown);
        feed.Send(DeathTopic, [], false);
        await Assert.That(feed.Devices[NodeKey].Status).IsEqualTo(DeviceStatus.Offline);
    }

    /// <summary>Checks that lost messages are counted and that repeated messages are not.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LostMessagesAreCountedAsync()
    {
        var feed = new DeviceFeed();
        Send(feed, "NBIRTH 1 255", static payload => payload.Metric(Speed, null, Int32, static metric => metric.Number(IntField, 1)));
        Send(feed, "DDATA 2 0", static _ => { });
        await Assert.That(feed.Devices[NodeKey].Note).IsEmpty();
        await Assert.That(feed.Devices[DeviceKey].Note).StartsWith("The birth was not received.");
        Send(feed, "DDATA 3 3", static _ => { });
        const string lost = "Lost messages: 2 (gaps in the sequence)";
        await Assert.That(feed.Devices[NodeKey].Note).IsEqualTo(lost);
        Send(feed, "NDATA 2 2", static payload => payload.Metric(Speed, null, Int32, static metric => metric.Number(IntField, IntField)));
        Send(feed, "NBIRTH 1 255", static _ => { });
        await Assert.That(feed.Find(NodeKey, Speed)!.Value).IsEqualTo("1");
        await Assert.That(feed.Devices[NodeKey].Note).IsEqualTo(lost);
        feed.Send("spBv1.0/plant/NDATA/line1", [], false);
        await Assert.That(feed.Devices[NodeKey].Note).IsEqualTo(lost);
        Send(feed, SecondBirth, static _ => { });
        await Assert.That(feed.Devices[NodeKey].Note).IsEmpty();
        feed.Send("spBv1.0/other/DDATA/line/pump", SparkplugBuilder.Create(1, 1).ToArray(), false);
        feed.Send("spBv1.0/other/DDATA/line/pump", SparkplugBuilder.Create(1, IntField).ToArray(), false);
        await Assert.That(feed.Devices.ContainsKey("Sparkplug B other/line")).IsFalse();
    }

    /// <summary>Checks a metric whose birth was not received.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnknownAliasIsShownAsync()
    {
        var feed = new DeviceFeed();
        Send(feed, "NDATA 1 1", static payload => payload.Metric(string.Empty, IntField, 0, static metric => metric.Number(IntField, 1)).Metric(string.Empty, null, 0, static _ => { }));
        await Assert.That(feed.Find(NodeKey, "Alias 10")!.Value).IsEqualTo("1");
        await Assert.That(feed.Find(NodeKey, string.Empty)!.Kind).IsEqualTo("Unknown");
        Send(feed, SecondBirth, static payload => payload.Metric(Speed, IntField, UInt64, static _ => { }));
        Send(feed, "NDATA 3 1", static payload => payload.Metric(string.Empty, IntField, 0, static metric => metric.Number(LongField, ulong.MaxValue)));
        await Assert.That(feed.Registry.GetEntities(NodeKey)).Count().IsEqualTo(1);
        await Assert.That(feed.Find(NodeKey, Speed)!.Value).IsEqualTo("18446744073709551615");
    }

    /// <summary>Checks the display of each data type.</summary>
    /// <param name="type">The data type.</param>
    /// <param name="field">The field of the value.</param>
    /// <param name="bits">The bits of the value.</param>
    /// <param name="expected">The displayed value.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments((int)SparkplugDataType.Int8, 10, 0xFFUL, "-1")]
    [Arguments((int)SparkplugDataType.Int16, 10, 0xFFFFFFFEUL, "-2")]
    [Arguments((int)SparkplugDataType.Int64, 11, ulong.MaxValue, "-1")]
    [Arguments((int)SparkplugDataType.UInt32, 10, 0xFFFFFFFFUL, "4294967295")]
    [Arguments((int)SparkplugDataType.DateTime, 11, 1000UL, "1970-01-01T00:00:01.0000000+00:00")]
    [Arguments((int)SparkplugDataType.DateTime, 11, ulong.MaxValue, "18446744073709551615")]
    [Arguments((int)SparkplugDataType.Boolean, 14, 0UL, "false")]
    [Arguments((int)SparkplugDataType.Boolean, 14, 1UL, "true")]
    [Arguments((int)SparkplugDataType.Unknown, 5, 1UL, "")]
    [Arguments((int)SparkplugDataType.Int32, 7, 0UL, "")]
    [Arguments((int)SparkplugDataType.Int32, 7, 1UL, "null")]
    public async Task NumberIsShownAsync(int type, int field, ulong bits, string expected)
    {
        var feed = new DeviceFeed();
        Send(feed, FirstBirth, payload => payload.Metric(Speed, null, type, metric => metric.Number(field, bits)));
        await Assert.That(feed.Find(NodeKey, Speed)!.Value).IsEqualTo(expected);
    }

    /// <summary>Checks the display of floating point numbers, texts and other content.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task OtherContentIsShownAsync()
    {
        const int floatField = 12;
        const int doubleField = 13;
        const int textField = 15;
        const int bytesField = 16;
        var feed = new DeviceFeed();
        Send(feed, FirstBirth, static payload => payload
            .Metric("Float", null, (int)SparkplugDataType.Float, static metric => metric.Tag(floatField, SparkplugBuilder.Fixed32).Append(Convert.FromHexString("0000C03F")))
            .Metric("Real", null, (int)SparkplugDataType.Double, static metric => metric.Tag(doubleField, SparkplugBuilder.Fixed64).Append(Convert.FromHexString("000000000000D0BF")))
            .Metric("Text", null, (int)SparkplugDataType.String, static metric => metric.Text(textField, "Größe"))
            .Metric("Bytes", null, (int)SparkplugDataType.Bytes, static metric => metric.Nested(bytesField, [1, 1, 1])));
        await Assert.That(feed.Find(NodeKey, "Float")!.Value).IsEqualTo("1.5");
        await Assert.That(feed.Find(NodeKey, "Real")!.Value).IsEqualTo("-0.25");
        await Assert.That(feed.Find(NodeKey, "Text")!.Value).IsEqualTo("Größe");
        await Assert.That(feed.Find(NodeKey, "Bytes")!.Value).IsEqualTo("3 bytes");
    }

    /// <summary>Checks that a damaged payload is explained.</summary>
    /// <param name="payload">The payload in hexadecimal digits.</param>
    /// <param name="problem">The problem.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("08", "The payload is not complete.")]
    [Arguments("0880", "The payload is not complete.")]
    [Arguments("1205", "The payload is not complete.")]
    [Arguments("12FFFFFFFFFFFFFFFFFF01", "The payload is not complete.")]
    [Arguments("0900", "The payload is not complete.")]
    [Arguments("0D00", "The payload is not complete.")]
    [Arguments("0B", "The payload contains an unknown field type.")]
    [Arguments("08FFFFFFFFFFFFFFFFFFFF01", "The payload contains a number that is too long.")]
    public async Task DamagedPayloadIsExplainedAsync(string payload, string problem)
    {
        var feed = new DeviceFeed();
        feed.Send("spBv1.0/plant/NBIRTH/line1", Convert.FromHexString(payload), false);
        await Assert.That(feed.Devices[NodeKey].Note).IsEqualTo($"The payload is damaged: {problem}");
    }

    /// <summary>Checks the state of host applications.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="status">The displayed state.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("STATE/scada", "ONLINE", (int)DeviceStatus.Online)]
    [Arguments("STATE/scada", "OFFLINE", (int)DeviceStatus.Offline)]
    [Arguments("spBv1.0/STATE/scada", """{"online":true,"timestamp":1}""", (int)DeviceStatus.Online)]
    [Arguments("spBv1.0/STATE/scada", """{"online":false}""", (int)DeviceStatus.Offline)]
    [Arguments("spBv1.0/STATE/scada", "?", (int)DeviceStatus.Unknown)]
    public async Task HostApplicationIsShownAsync(string topic, string payload, int status)
    {
        var feed = new DeviceFeed();
        feed.Send(topic, payload);
        await Assert.That(feed.Devices["Sparkplug B STATE scada"].Status).IsEqualTo((DeviceStatus)status);
        await Assert.That(feed.Devices["Sparkplug B STATE scada"].Model).IsEqualTo("Host application");
    }

    /// <summary>Checks that commands and other topics do not create devices.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("spBv1.0/plant/NCMD/line1")]
    [Arguments("spBv1.0/plant/DCMD/line1/pump")]
    [Arguments("spBv1.0/plant")]
    [Arguments("STATE")]
    public async Task OtherTopicIsIgnoredAsync(string topic)
    {
        var feed = new DeviceFeed();
        feed.Send(topic, string.Empty);
        await Assert.That(feed.Devices).IsEmpty();
    }

    /// <summary>Adds the number of a session.</summary>
    /// <param name="payload">The payload.</param>
    /// <param name="number">The number.</param>
    /// <returns>The same builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static SparkplugBuilder AddSession(SparkplugBuilder payload, ulong number) =>
        payload.Metric("bdSeq", null, UInt64, metric => metric.Number(LongField, number));

    /// <summary>Sends a message of the edge node, or of its device when the type starts with the letter D.</summary>
    /// <param name="feed">The recognized devices.</param>
    /// <param name="header">The type, the time and the sequence number.</param>
    /// <param name="write">Adds the metrics.</param>
    private static void Send(DeviceFeed feed, string header, Action<SparkplugBuilder> write)
    {
        var parts = header.Split(' ');
        var payload = SparkplugBuilder.Create(ulong.Parse(parts[1], CultureInfo.InvariantCulture), ulong.Parse(parts[^1], CultureInfo.InvariantCulture));
        write(payload);
        feed.Send($"spBv1.0/plant/{parts[0]}/line1{(parts[0].StartsWith('D') ? "/pump" : string.Empty)}", payload.ToArray(), false);
    }
}
