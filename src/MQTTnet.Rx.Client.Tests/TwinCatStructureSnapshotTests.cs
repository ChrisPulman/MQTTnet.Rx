// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using MQTTnet.Rx.Client.Tests.Helpers;
using TUnit.Assertions.Enums;
#if REACTIVE_SHIM
using CP.Collections.Reactive;
using MQTTnet.Rx.TwinCAT.Reactive;
#else
using CP.Collections;
using MQTTnet.Rx.TwinCAT;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the values of a TwinCAT structure snapshot while the table is loaded again.</summary>
public sealed class TwinCatStructureSnapshotTests
{
    /// <summary>The topic prefix of the published members.</summary>
    private const string TopicPrefix = "tc/snapshot";

    /// <summary>The topic of the first nested member.</summary>
    private const string SpeedTopic = $"{TopicPrefix}/Drive/Speed";

    /// <summary>The topic of the second nested member.</summary>
    private const string TorqueTopic = $"{TopicPrefix}/Drive/Torque";

    /// <summary>The first loaded value.</summary>
    private const int FirstValue = 11;

    /// <summary>The second loaded value.</summary>
    private const int SecondValue = 12;

    /// <summary>The upper bound for asynchronous work.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies a member that a reload has removed for a moment is not published as null.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task MemberClearedByReload_IsPublishedWithItsLoadedValueAsync()
    {
        using var cleared = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var structure = new HashTableRx(useUpperCase: false);
        structure.SetStructure(new Drive { Speed = FirstValue, Torque = FirstValue });
        var messages = new List<(string Topic, string Payload)>();
        Task? reload = null;
        structure.PropertyChanging += (_, _) =>
        {
            cleared.Set();
            _ = release.Wait(Timeout);
        };

        using var subscription = structure.ObserveTcStructureMessages(CreateOptions()).Subscribe(message =>
        {
            messages.Add(message);
            if (reload is null)
            {
                reload = Task.Run(() => structure.SetStructure(new Drive { Speed = SecondValue, Torque = SecondValue }));
                _ = cleared.Wait(Timeout);
            }
        });
        release.Set();
        await reload!.WaitAsync(Timeout);

        await Assert.That(messages).IsEquivalentTo(
        [
            ($"{TopicPrefix}/{nameof(Drive.Speed)}", "11"),
            ($"{TopicPrefix}/{nameof(Drive.Speed)}", "12"),
            ($"{TopicPrefix}/{nameof(Drive.Torque)}", "12"),
        ],
        CollectionOrdering.Matching);
    }

    /// <summary>Verifies a snapshot does not publish the values of a nested table that a reload has replaced.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task NestedTableReplacedByReload_IsNotPublishedAfterTheNewValuesAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);
        structure.SetStructure(new Rig { Drive = new() { Speed = FirstValue, Torque = FirstValue } });
        var messages = new List<(string Topic, string Payload)>();
        var reloaded = false;

        using var subscription = structure.ObserveTcStructureMessages(CreateOptions()).Subscribe(message =>
        {
            messages.Add(message);
            if (!reloaded)
            {
                reloaded = true;
                structure.SetStructure(new Rig { Drive = new() { Speed = SecondValue, Torque = SecondValue } });
            }
        });

        await Assert.That(messages).IsEquivalentTo([(SpeedTopic, "11"), (SpeedTopic, "12"), (TorqueTopic, "12")], CollectionOrdering.Matching);
    }

    /// <summary>Verifies a publication starts with the current value and not with the last change the table announced.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ChangeAnnouncedBeforeSubscription_IsNotReplayedAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);
        using (structure.ObserveAll.Subscribe(static _ => { }))
        {
            structure[nameof(Drive.Speed)] = FirstValue;
        }

        structure[nameof(Drive.Speed)] = SecondValue;
        var payloads = new List<string>();

        using var subscription = structure.ObserveTcStructureMessages(CreateOptions())
            .Subscribe(message => payloads.Add(message.Payload));
        structure[nameof(Drive.Speed)] = FirstValue;

        await Assert.That(payloads).IsEquivalentTo(["12", "11"], CollectionOrdering.Matching);
    }

    /// <summary>Verifies a member without a value is still published as null.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task MemberWithoutValue_IsPublishedAsNullAsync()
    {
        using var structure = new HashTableRx(useUpperCase: false);
        structure.Add(nameof(Drive.Speed), (object?)null);
        var payloads = new List<string>();

        using var subscription = structure.ObserveTcStructureMessages(CreateOptions())
            .Subscribe(message => payloads.Add(message.Payload));

        await Assert.That(payloads).IsEquivalentTo(["null"]);
    }

    /// <summary>Verifies the subscription to a disposed table ends with an error and does not throw.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DisposedTable_EndsTheMessagesWithAnErrorAsync()
    {
        var structure = new HashTableRx(useUpperCase: false);
        structure.Dispose();
        using var mqtt = new MockMqttClient();
        using var clients = new TestSignal<IMqttClient>();
        var failures = new List<Exception>();

        using var publication = clients.PublishTcStructure(structure, CreateOptions())
            .Subscribe(static _ => { }, failures.Add);
        clients.OnNext(mqtt);

        await Assert.That(failures).Count().IsEqualTo(1);
        await Assert.That(failures[0]).IsTypeOf<ObjectDisposedException>();
    }

    /// <summary>Creates the publication settings.</summary>
    /// <returns>The settings.</returns>
    private static TwinCatStructureOptions CreateOptions() => new() { TopicPrefix = TopicPrefix };

    /// <summary>Provides a nested PLC structure.</summary>
    private sealed class Rig
    {
        /// <summary>Gets or sets the drive.</summary>
        public Drive Drive { get; set; } = new();
    }

    /// <summary>Provides the members of a drive.</summary>
    private sealed class Drive
    {
        /// <summary>Gets or sets the measured speed.</summary>
        public int Speed { get; set; }

        /// <summary>Gets or sets the measured torque.</summary>
        public int Torque { get; set; }
    }
}
#endif
