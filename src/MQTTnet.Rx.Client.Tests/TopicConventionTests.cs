// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the optional checks for topic naming conventions.</summary>
public sealed class TopicConventionTests
{
    /// <summary>The options that include convention checks.</summary>
    private static readonly TopicDiagnosticsOptions Conventions = new() { IncludeConventions = true };

    /// <summary>Verifies each broken convention is reported once and only on request.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="expected">The expected issues.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("plant/value", "")]
    [Arguments("plant 1/line\t2", "ContainsWhitespace")]
    [Arguments("/plant", "LeadingSlash")]
    [Arguments("plant//a//b", "ConsecutiveSlash")]
    [Arguments("// a", "ContainsWhitespace,LeadingSlash,ConsecutiveSlash")]
    public async Task FindReportsConventionsOnRequestAsync(string topic, string expected)
    {
        var message = new MqttApplicationMessage { Topic = topic }.ToReceivedMqttMessage();
        var issues = TopicDiagnostics.Find(message, Conventions);
        var kinds = new string[issues.Count];
        for (var index = 0; index < kinds.Length; index++)
        {
            kinds[index] = issues[index].Kind.ToString();
            await Assert.That(issues[index].Topic).IsEqualTo(topic);
        }

        await Assert.That(string.Join(',', kinds)).IsEqualTo(expected);
        await Assert.That(TopicDiagnostics.Find(message)).IsEmpty();
        await Assert.That(TopicDiagnostics.Find(message, TopicDiagnosticsOptions.Default)).IsEmpty();
    }

    /// <summary>Verifies convention checks do not replace the validity checks.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FindKeepsValidityChecksAsync()
    {
        var message = new MqttApplicationMessage { Topic = "/plant/+" }.ToReceivedMqttMessage();

        await Assert.That(TopicDiagnostics.Find(message, Conventions)[0].Kind).IsEqualTo(TopicIssueKind.ContainsWildcard);
        await Assert.That(TopicDiagnostics.Find(message, Conventions)[1].Kind).IsEqualTo(TopicIssueKind.LeadingSlash);
        await Assert.That(TopicDiagnostics.Find(message with { Topic = null! }, Conventions)[0].Kind).IsEqualTo(TopicIssueKind.EmptyTopic);
    }

    /// <summary>Verifies missing arguments are rejected.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task FindRejectsMissingArgumentsAsync()
    {
        var message = new MqttApplicationMessage { Topic = "plant" }.ToReceivedMqttMessage();

        await Assert.That(static () => TopicDiagnostics.Find(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => TopicDiagnostics.Find(message, null!)).Throws<ArgumentNullException>();
    }
}
