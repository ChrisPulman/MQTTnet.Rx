// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Monitoring;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the topic conditions of the lists.</summary>
public sealed class TopicPatternTests
{
    /// <summary>Checks which topics a text selects.</summary>
    /// <param name="text">The entered text.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="isSelected">Whether the topic is selected.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("", "plant/line1/state", true)]
    [Arguments(" LINE1 ", "plant/line1/state", true)]
    [Arguments("line2", "plant/line1/state", false)]
    [Arguments("plant/+/state", "plant/line1/state", true)]
    [Arguments("plant/+/state", "plant/line1/speed", false)]
    [Arguments("plant/#", "plant/line1/state", true)]
    [Arguments("plant/#", "plant", true)]
    [Arguments("PLANT/#", "plant/line1", false)]
    [Arguments("$share/group/plant/+", "plant/line1", true)]
    public async Task TextSelectsTopicsAsync(string text, string topic, bool isSelected)
    {
        var pattern = new TopicPattern(text);
        await Assert.That(pattern.IsValid).IsTrue();
        await Assert.That(pattern.Matches(topic)).IsEqualTo(isSelected);
    }

    /// <summary>Checks that a wildcard at a wrong place selects nothing.</summary>
    /// <param name="text">The entered text.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("plant/#/state")]
    [Arguments("plant/line+/state")]
    [Arguments("plant#")]
    public async Task InvalidFilterSelectsNothingAsync(string text)
    {
        var pattern = new TopicPattern(text);
        await Assert.That(pattern.IsValid).IsFalse();
        await Assert.That(pattern.Matches(text)).IsFalse();
    }

    /// <summary>Checks that the filter of a branch does not select topics with a similar name.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task BranchExcludesSimilarNamesAsync()
    {
        var pattern = new TopicPattern(TopicPattern.ForBranch("plant/line1"));
        await Assert.That(pattern.Matches("plant/line1")).IsTrue();
        await Assert.That(pattern.Matches("plant/line1/state")).IsTrue();
        await Assert.That(pattern.Matches("plant/line10")).IsFalse();
        await Assert.That(TopicPattern.Any.Matches("plant/line10")).IsTrue();
    }
}
