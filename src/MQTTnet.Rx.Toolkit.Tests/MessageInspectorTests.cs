// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.MessageChecks;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the checks of topics, payloads and retain flags and the groups of their findings.</summary>
public sealed class MessageInspectorTests
{
    /// <summary>The topic used by the tests.</summary>
    private const string Topic = "plant/value";

    /// <summary>The number of messages after which a topic is known.</summary>
    private const int KnownMessages = 5;

    /// <summary>The number of remembered topics.</summary>
    private const int MaximumTopics = 100;

    /// <summary>Checks that topics are compared with the rules and conventions of MQTT.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="kind">The name of the expected finding, or an empty text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments(Topic, "")]
    [Arguments("", nameof(IssueKind.EmptyTopic))]
    [Arguments("plant/#", nameof(IssueKind.WildcardInTopic))]
    [Arguments("plant/line 1", nameof(IssueKind.Whitespace))]
    [Arguments("/plant", nameof(IssueKind.LeadingSlash))]
    [Arguments("plant//value", nameof(IssueKind.EmptyLevel))]
    public async Task TopicsAreCheckedAsync(string topic, string kind)
    {
        var issues = Inspect(MessageSamples.Observe(topic, "1"));
        await Assert.That(DescribeKinds(issues)).IsEqualTo(kind);
    }

    /// <summary>Checks payloads that do not match their declaration or the start of their own content.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SinglePayloadsAreCheckedAsync()
    {
        await Assert.That(DescribeKinds(Inspect(MessageSamples.Observe(Topic, "{\"value\":1}")))).IsEmpty();
        await Assert.That(DescribeKinds(Inspect(MessageSamples.Observe(Topic, " {\"value\":")))).IsEqualTo(nameof(IssueKind.InvalidJson));
        await Assert.That(DescribeKinds(Inspect(MessageSamples.Observe(Topic, "[started]")))).IsEmpty();
        await Assert.That(DescribeKinds(Inspect(Create([0xFF, 0x00], string.Empty)))).IsEmpty();
        await Assert.That(DescribeKinds(Inspect(Create([0xFF, 0x00], "image/png")))).IsEmpty();
        var text = Inspect(Create([0xFF, 0x00], "text/plain"));
        await Assert.That(DescribeKinds(text)).IsEqualTo(nameof(IssueKind.InvalidText));
        await Assert.That(text.Read().Groups[0].Detail).IsEqualTo("The payload is not valid UTF-8. The content type declares text.");
        await Assert.That(DescribeKinds(Inspect(Create("no JSON"u8.ToArray(), "application/json")))).IsEqualTo(nameof(IssueKind.DeclaredFormat));
    }

    /// <summary>Checks that a payload is compared with the earlier payloads of its topic, and that every bad one is counted.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PayloadsAreComparedWithEarlierOnesAsync()
    {
        var issues = new IssueLog(IssueLog.DefaultMaximumGroups);
        var inspector = new MessageInspector(issues, MaximumTopics);
        Repeat(inspector, "{\"value\":1}");
        inspector.Inspect(MessageSamples.Observe(Topic, "offline"));
        inspector.Inspect(MessageSamples.Observe(Topic, "offline"));
        await Assert.That(DescribeKinds(issues)).IsEqualTo(nameof(IssueKind.InvalidJson));
        await Assert.That(issues.Read().Groups[0].Count).IsEqualTo(1 + 1);
        await Assert.That(issues.Read().Groups[0].Detail).IsEqualTo("The earlier messages of this topic were JSON.");
        issues.Clear();
        inspector.Inspect(Create([0xFF, 0x00], string.Empty));
        inspector.Inspect(Create([0x01], string.Empty));
        await Assert.That(DescribeKinds(issues)).IsEqualTo(nameof(IssueKind.InvalidText));
        await Assert.That(issues.Read().Groups[0].ClientCount).IsEqualTo(1 + 1);
        await Assert.That(issues.Read().Groups[0].Detail).IsEqualTo("The payload contains control characters. The earlier messages of this topic were text.");
    }

    /// <summary>Checks that a topic with binary data accepts other binary data.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BinaryTopicsAreAcceptedAsync()
    {
        var issues = new IssueLog(IssueLog.DefaultMaximumGroups);
        var inspector = new MessageInspector(issues, MaximumTopics);
        for (var count = 0; count <= KnownMessages; count++)
        {
            inspector.Inspect(Create([0xFF, 0x00], string.Empty));
        }

        inspector.Inspect(MessageSamples.Observe(Topic, "text"));
        inspector.Inspect(Create([0xFF, 0x00], string.Empty));
        await Assert.That(DescribeKinds(issues)).IsEmpty();
    }

    /// <summary>Checks the payload limit and the comparison with the usual size.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LargePayloadsAreFoundAsync()
    {
        const int limit = 4 * MessageInspector.BytesPerKilobyte;
        var issues = new IssueLog(IssueLog.DefaultMaximumGroups);
        var inspector = new MessageInspector(issues, MaximumTopics) { PayloadLimit = limit };
        inspector.Inspect(MessageSamples.Observe(Topic, new('x', limit)));
        await Assert.That(DescribeKinds(issues)).IsEmpty();
        inspector.Inspect(MessageSamples.Observe(Topic, new('x', limit + 1)));
        await Assert.That(DescribeKinds(issues)).IsEqualTo(nameof(IssueKind.LargePayload));
        await Assert.That(issues.Read().Groups[0].Detail).EndsWith("bytes are more than the limit of 4 KB.");
        const string other = "plant/other";
        for (var count = 0; count < KnownMessages; count++)
        {
            inspector.Inspect(MessageSamples.Observe(other, "0123456789"));
        }

        issues.Clear();
        inspector.Inspect(MessageSamples.Observe(other, new('x', MessageInspector.BytesPerKilobyte)));
        await Assert.That(DescribeKinds(issues)).IsEmpty();
        inspector.Inspect(MessageSamples.Observe(other, new('x', limit)));
        await Assert.That(issues.Read().Groups[0].Detail).EndsWith("times the usual size of this topic.");
        issues.Clear();
        for (var count = 0; count < KnownMessages; count++)
        {
            inspector.Inspect(MessageSamples.Observe("plant/image", new('x', MessageInspector.BytesPerKilobyte + 1)));
        }

        inspector.Inspect(MessageSamples.Observe("plant/image", new('x', limit)));
        await Assert.That(DescribeKinds(issues)).IsEmpty();
    }

    /// <summary>Checks the use of the retain flag.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RetainFlagIsCheckedAsync()
    {
        var issues = new IssueLog(IssueLog.DefaultMaximumGroups);
        var inspector = new MessageInspector(issues, MaximumTopics);
        var value = MessageSamples.Create(Topic, "1");
        inspector.Inspect(MessageSamples.FromBroker(value));
        inspector.Inspect(MessageSamples.FromBroker(value with { Retain = true }));
        inspector.Inspect(MessageSamples.FromClient(value));
        await Assert.That(DescribeKinds(issues)).IsEmpty();
        inspector.Inspect(MessageSamples.FromBroker(value));
        await Assert.That(DescribeKinds(issues)).IsEqualTo(nameof(IssueKind.OutdatedRetained));
        issues.Clear();
        inspector.Inspect(MessageSamples.FromBroker(MessageSamples.Create(Topic, string.Empty) with { Retain = true }));
        inspector.Inspect(MessageSamples.FromBroker(value));
        await Assert.That(DescribeKinds(issues)).IsEqualTo(nameof(IssueKind.ClearedRetained));
        issues.Clear();
        inspector.Inspect(MessageSamples.FromClient(value with { Topic = "plant/valve/SET", Retain = true }));
        inspector.Inspect(MessageSamples.FromClient(value with { Topic = "restart", Retain = true }));
        inspector.Inspect(MessageSamples.FromClient(value with { Topic = "plant/valve/cmd" }));
        await Assert.That(DescribeKinds(issues)).IsEqualTo($"{nameof(IssueKind.RetainedCommand)} {nameof(IssueKind.RetainedCommand)}");
    }

    /// <summary>Checks that topics with different letter case are found and that only a limited number of topics is remembered.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LetterCaseIsComparedAsync()
    {
        var issues = new IssueLog(IssueLog.DefaultMaximumGroups);
        var inspector = new MessageInspector(issues, 1 + 1);
        inspector.Inspect(MessageSamples.Observe(Topic, "1"));
        inspector.Inspect(MessageSamples.Observe("Plant/value", "1"));
        inspector.Inspect(MessageSamples.Observe("PLANT/value", "1"));
        inspector.Inspect(MessageSamples.Observe(Topic, "1"));
        var groups = issues.Read().Groups;
        await Assert.That(groups).Count().IsEqualTo(1);
        await Assert.That(groups[0].Topic).IsEqualTo("Plant/value");
        await Assert.That(groups[0].KindName).IsEqualTo("Letter case differs");
        await Assert.That(groups[0].Detail).StartsWith("plant/value is also in use.");
    }

    /// <summary>Checks that a repeated problem uses one group with counts and that the number of groups is limited.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RepeatedProblemsShareGroupAsync()
    {
        var issues = new IssueLog(1);
        var message = MessageSamples.Create(Topic, "1");
        issues.Add(MessageSamples.FromBroker(message), IssueKind.InvalidJson, "first");
        issues.Add(MessageSamples.FromBroker(message), IssueKind.InvalidJson, "second");
        issues.Add(MessageSamples.FromClient(message with { Timestamp = MessageSamples.Time.AddSeconds(1) }), IssueKind.InvalidJson, "third");
        issues.Add(MessageSamples.FromClient(message), IssueKind.LargePayload, "other");
        var report = issues.Read();
        await Assert.That(report.UnlistedCount).IsEqualTo(1);
        await Assert.That(report.Groups).Count().IsEqualTo(1);
        var group = report.Groups[0];
        await Assert.That(group).IsEqualTo(
            new(IssueKind.InvalidJson, Topic, 1, 1 + 1, MessageSamples.Time, MessageSamples.Time.AddSeconds(1), "third"));
        await Assert.That(group.Count).IsEqualTo(1 + 1);
        await Assert.That(group.Severity).IsEqualTo(IssueSeverity.Error);
        issues.Clear();
        await Assert.That(issues.Read().Groups).IsEmpty();
        await Assert.That(issues.Read().UnlistedCount).IsEqualTo(0);
    }

    /// <summary>Checks that every check has a name of its own and an importance.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ChecksAreDescribedAsync()
    {
        HashSet<string> names = [];
        foreach (var kind in Enum.GetValues<IssueKind>())
        {
            await Assert.That(names.Add(kind.DisplayName)).IsTrue();
        }

        await Assert.That(IssueKind.InvalidJson.Severity).IsEqualTo(IssueSeverity.Error);
        await Assert.That(IssueKind.LargePayload.Severity).IsEqualTo(IssueSeverity.Warning);
        await Assert.That(IssueKind.ClearedRetained.Severity).IsEqualTo(IssueSeverity.Hint);
        await Assert.That(IssueKind.EmptyLevel.Severity).IsEqualTo(IssueSeverity.Hint);
        await Assert.That(IssueKind.LetterCase.IsConvention).IsFalse();
        await Assert.That(IssueKind.LeadingSlash.IsConvention).IsTrue();
        await Assert.That(TopicIssueKind.InvalidPayload.ToIssueKind()).IsEqualTo(IssueKind.DeclaredFormat);
    }

    /// <summary>Creates a message observed by the client.</summary>
    /// <param name="payload">The payload.</param>
    /// <param name="contentType">The content type, or an empty text.</param>
    /// <returns>The observed message.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ObservedMessage Create(byte[] payload, string contentType) =>
        MessageSamples.FromClient(MessageSamples.Create(Topic, payload, message => message.ContentType = contentType.Length == 0 ? null : contentType));

    /// <summary>Lists the found checks.</summary>
    /// <param name="issues">The findings.</param>
    /// <returns>The names, separated by spaces.</returns>
    private static string DescribeKinds(IssueLog issues)
    {
        var text = new StringBuilder();
        foreach (var group in issues.Read().Groups)
        {
            _ = text.Append(text.Length == 0 ? string.Empty : " ").Append(group.Kind);
        }

        return text.ToString();
    }

    /// <summary>Checks a single message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The findings.</returns>
    private static IssueLog Inspect(ObservedMessage message)
    {
        var issues = new IssueLog(IssueLog.DefaultMaximumGroups);
        new MessageInspector(issues, MaximumTopics).Inspect(message);
        return issues;
    }

    /// <summary>Passes as many equal messages as are needed to know a topic.</summary>
    /// <param name="inspector">The checks.</param>
    /// <param name="payload">The payload text.</param>
    private static void Repeat(MessageInspector inspector, string payload)
    {
        for (var count = 0; count < KnownMessages; count++)
        {
            inspector.Inspect(MessageSamples.Observe(Topic, payload));
        }
    }
}
