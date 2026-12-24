// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using System.Runtime.CompilerServices;
using IoT.Driver.Core;
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using CP.Collections.Reactive;
using IoT.Driver.TwinCATRx.Core.Reactive;
using IoT.Driver.TwinCATRx.Reactive;
using MQTTnet.Rx.TwinCAT.Reactive;
#else
using CP.Collections;
using IoT.Driver.TwinCATRx;
using IoT.Driver.TwinCATRx.Core;
using MQTTnet.Rx.TwinCAT;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies that a TwinCAT write bridge never writes a message that arrived before the bridge started.</summary>
public sealed class TwinCatOldMessageTests
{
    /// <summary>The topic of the bridges.</summary>
    private const string Topic = OldMessageScenario.Topic;

    /// <summary>The variable, member and tag that the bridges write.</summary>
    private const string Name = "Value";

    /// <summary>The write limit, which no test reaches.</summary>
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromMinutes(1);

    /// <summary>Verifies the bridges that write values and structures.</summary>
    /// <param name="bridge">The write method.</param>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task Values_WriteOnlyNewMessagesAsync(
        [Matrix("SubscribeTcTag", "WithIdentifier", "SubscribeTcStructMember", "SubscribeTcStructWrite")] string bridge,
        [Matrix] bool resilient)
    {
        using var ads = new InMemoryAdsClient();
        using var table = new HashTableRx(useUpperCase: false);
        await OldMessageScenario.AssertAsync(resilient, (client, scenario) => (bridge, resilient) switch
        {
            ("SubscribeTcTag", false) => client.Raw.SubscribeTcTag(Topic, Name, ads, scenario.Parse<int>, Ignore),
            ("SubscribeTcTag", true) => client.Resilient.SubscribeTcTag(Topic, Name, ads, scenario.Parse<int>, Ignore),
            ("WithIdentifier", false) => client.Raw.SubscribeTcTag(Topic, Name, ads, "id", scenario.Parse<int>, Ignore),
            ("WithIdentifier", true) => client.Resilient.SubscribeTcTag(Topic, Name, ads, "id", scenario.Parse<int>, Ignore),
            ("SubscribeTcStructMember", false) => client.Raw.SubscribeTcStructMember(Topic, Name, table, scenario.Parse<int>, Ignore),
            ("SubscribeTcStructMember", true) => client.Resilient.SubscribeTcStructMember(Topic, Name, table, scenario.Parse<int>, Ignore),
            (_, false) => client.Raw.SubscribeTcStructWrite(Topic, Name, table, scenario.Parse<int>, Ignore),
            _ => client.Resilient.SubscribeTcStructWrite(Topic, Name, table, scenario.Parse<int>, Ignore),
        });
    }

    /// <summary>Verifies the bridges that write logical tags.</summary>
    /// <param name="bulk">Whether to write several tags.</param>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public async Task LogicalTags_WriteOnlyNewMessagesAsync([Matrix] bool bulk, [Matrix] bool resilient)
    {
        using var ads = new InMemoryAdsClient();
        using var tags = new TwinCatLogicalTagClient(ads);
        await OldMessageScenario.AssertAsync(resilient, (client, scenario) => (bulk, resilient) switch
        {
            (false, false) => client.Raw.SubscribeTcLogicalTag(Topic, Name, tags, scenario.Parse<int>, Ignore, WriteTimeout),
            (false, true) => client.Resilient.SubscribeTcLogicalTag(Topic, Name, tags, scenario.Parse<int>, Ignore, WriteTimeout),
            (true, false) => client.Raw.SubscribeTcLogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore, WriteTimeout),
            _ => client.Resilient.SubscribeTcLogicalTags(Topic, tags, scenario.Parse<IReadOnlyCollection<LogicalTagValue>>, Ignore, WriteTimeout),
        });
    }

    /// <summary>Ignores the failure that the scenario causes for every payload.</summary>
    /// <param name="error">The failure.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Ignore(Exception error) => _ = error;
}
#endif
