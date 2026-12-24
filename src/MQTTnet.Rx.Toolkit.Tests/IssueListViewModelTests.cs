// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.MessageChecks;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the list of problems and the way from a problem to its messages.</summary>
public sealed class IssueListViewModelTests
{
    /// <summary>The number of rows in the first test.</summary>
    private const int ListedIssues = 3;

    /// <summary>The topic with invalid JSON.</summary>
    private const string StateTopic = "plant/state";

    /// <summary>Checks that problems are grouped, sorted by importance and filtered.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ProblemsAreListedByImportanceAsync()
    {
        await using var host = new ToolkitModelHost();
        var issues = host.Model.Issues;
        await Assert.That(issues.EmptyNote).IsEqualTo("No problems found in the observed messages.");
        issues.PayloadLimit = 1;
        host.Session.Outputs.ReportMessage(MessageSamples.Observe("/plant", "1"));
        host.Session.Outputs.ReportMessage(MessageSamples.Observe("plant/large", new('x', MessageInspector.BytesPerKilobyte + 1)));
        host.Session.Outputs.ReportMessage(MessageSamples.Observe(StateTopic, "{"));
        issues.Refresh();
        await Assert.That(issues.Rows).Count().IsEqualTo(ListedIssues);
        await Assert.That(issues.Rows[0].Data.Kind).IsEqualTo(IssueKind.InvalidJson);
        await Assert.That(issues.Rows[1].Data.Kind).IsEqualTo(IssueKind.LargePayload);
        await Assert.That(issues.Summary).IsEqualTo("Errors: 1. Warnings: 1. Hints: 1.");
        var row = issues.Rows[0];
        issues.Selected = row;
        host.Session.Outputs.ReportMessage(MessageSamples.Observe(StateTopic, "{"));
        issues.Refresh();
        await Assert.That(issues.Rows[0]).IsSameReferenceAs(row);
        await Assert.That(row.Data.Count).IsEqualTo(1 + 1);
        issues.ShowsConventions = false;
        await Assert.That(issues.Rows).Count().IsEqualTo(ListedIssues - 1);
        issues.TopicFilter = "other";
        await Assert.That(issues.EmptyNote).IsEqualTo("No problem matches the filter.");
        await issues.ClearCommand.Execute().FirstAsync();
        await Assert.That(issues.Summary).IsEqualTo("Errors: 0. Warnings: 0. Hints: 0.");
    }

    /// <summary>Checks that the payload limit stays in its range.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PayloadLimitHasRangeAsync()
    {
        await using var host = new ToolkitModelHost();
        var issues = host.Model.Issues;
        await Assert.That(issues.PayloadLimit).IsEqualTo(MessageInspector.DefaultPayloadLimit / MessageInspector.BytesPerKilobyte);
        issues.PayloadLimit = 0;
        await Assert.That(issues.PayloadLimit).IsEqualTo(1);
        issues.PayloadLimit = int.MaxValue;
        await Assert.That(issues.PayloadLimit).IsEqualTo(issues.MaximumLimit);
    }

    /// <summary>Checks that a full list is explained.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FullListIsExplainedAsync()
    {
        await using var host = new ToolkitModelHost();
        for (var index = 0; index <= IssueLog.DefaultMaximumGroups; index++)
        {
            host.Session.Outputs.ReportMessage(MessageSamples.Observe($"/{index}", "1"));
        }

        host.Model.Issues.Refresh();
        await Assert.That(host.Model.Issues.Summary).EndsWith("The list is full. 1 more findings are not listed.");
    }

    /// <summary>Checks that the messages of a topic can be opened from another table.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MessagesOfProblemAreOpenedAsync()
    {
        await using var host = new ToolkitModelHost();
        var model = host.Model;
        host.Session.Outputs.ReportMessage(MessageSamples.Observe(StateTopic, "{"));
        host.Session.Outputs.ReportMessage(MessageSamples.Observe("plant/other", "1"));
        model.History.Filter.Text = "hidden";
        await model.ShowMessagesCommand.Execute(StateTopic).FirstAsync();
        await Assert.That(model.IsMessagesTabOpen).IsTrue();
        await Assert.That(model.History.Filter.Topic).IsEqualTo("plant/state/#");
        await Assert.That(model.History.Rows).Count().IsEqualTo(1);
        await model.ShowMessagesCommand.Execute(string.Empty).FirstAsync();
        await Assert.That(model.History.Rows).Count().IsEqualTo(1 + 1);
    }
}
