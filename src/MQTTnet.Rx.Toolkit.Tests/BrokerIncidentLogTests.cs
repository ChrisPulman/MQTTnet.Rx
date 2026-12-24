// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the list of broker problems and the limited pages of the monitor.</summary>
public sealed class BrokerIncidentLogTests
{
    /// <summary>The client identifier used by the tests.</summary>
    private const string ClientId = "plc";

    /// <summary>The reason used by the tests.</summary>
    private const string Reason = "reason";

    /// <summary>Checks that equal problems share an entry and that the newest entry is first.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task EqualProblemsShareEntryAsync()
    {
        const long repeated = 2;
        var clock = new ManualTimeProvider();
        var log = new BrokerIncidentLog(clock);
        log.Report(BrokerIncidentKind.NoSubscriber, ClientId, "a");
        log.Report(BrokerIncidentKind.MessageDropped, ClientId, "a");
        clock.Advance(TimeSpan.FromSeconds(1));
        log.Report(BrokerIncidentKind.NoSubscriber, ClientId, "a");
        log.Report(BrokerIncidentKind.ConnectionDenied, ClientId, Reason);
        log.Report(BrokerIncidentKind.ClientReplaced, ClientId, Reason);
        var (incidents, totals, unlisted) = log.Capture();
        await Assert.That(Array.ConvertAll(incidents, static incident => (incident.Problem, incident.Count))).IsEquivalentTo(new[]
        {
            ("Client ID used twice", 1L),
            ("Connection denied", 1L),
            ("Dropped, queue full", 1L),
            ("No subscriber", repeated),
        });
        await Assert.That(incidents[^1].LastSeen).IsEqualTo(clock.GetLocalNow());
        await Assert.That(totals).IsEqualTo(new(1, 1, 1, repeated));
        await Assert.That(unlisted).IsEqualTo(0);
    }

    /// <summary>Checks that a flood of different problems is counted but not listed without limit, and that other kinds still have room.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ListIsLimitedForEachKindAsync()
    {
        const int extra = 3;
        var log = new BrokerIncidentLog(TimeProvider.System);
        for (var index = 0; index < BrokerIncidentLog.MaximumPerKind + extra; index++)
        {
            log.Report(BrokerIncidentKind.NoSubscriber, ClientId, index.ToString(CultureInfo.InvariantCulture));
        }

        log.Report(BrokerIncidentKind.ConnectionDenied, ClientId, Reason);
        var (incidents, totals, unlisted) = log.Capture();
        await Assert.That(incidents).Count().IsEqualTo(BrokerIncidentLog.MaximumPerKind + 1);
        await Assert.That(incidents[0].Kind).IsEqualTo(BrokerIncidentKind.ConnectionDenied);
        await Assert.That(totals.MessagesWithoutSubscriber).IsEqualTo(BrokerIncidentLog.MaximumPerKind + extra);
        await Assert.That(unlisted).IsEqualTo(extra);

        log.Clear();
        log.Report(BrokerIncidentKind.NoSubscriber, ClientId, "again");
        var cleared = log.Capture();
        await Assert.That(cleared.Incidents).Count().IsEqualTo(1);
        await Assert.That(cleared.Totals.MessagesWithoutSubscriber).IsEqualTo(totals.MessagesWithoutSubscriber + 1);
        await Assert.That(cleared.Unlisted).IsEqualTo(0);
    }

    /// <summary>Checks that a page is limited and explains the missing entries.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PageExplainsMissingEntriesAsync()
    {
        const int extra = 5;
        const int first = 10;
        var sources = new int[BrokerPage<string>.Maximum + extra];
        for (var index = 0; index < sources.Length; index++)
        {
            sources[index] = index;
        }

        var limited = Create(static _ => true);
        var filtered = Create(static source => source < first);
        await Assert.That(limited.Items).Count().IsEqualTo(BrokerPage<string>.Maximum);
        await Assert.That(limited.Matches).IsEqualTo(sources.Length);
        await Assert.That(limited.Note).IsEqualTo($"Shows the first {BrokerPage<string>.Maximum:N0} of {sources.Length:N0} entries. Enter a filter to find the others.");
        await Assert.That(filtered.Items).Count().IsEqualTo(first);
        await Assert.That(filtered.Total).IsEqualTo(sources.Length);
        await Assert.That(filtered.Note).IsEqualTo($"{first:N0} of {sources.Length:N0} entries match the filter.");
        await Assert.That(BrokerPage<string>.Empty.Note).IsEmpty();

        BrokerPage<string> Create(Func<int, bool> matches) =>
            BrokerPage<string>.Create(sources, matches, static source => source.ToString(CultureInfo.InvariantCulture));
    }
}
