// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
using IoT.Driver.S7PlcRx.Reactive;
using IoT.Driver.S7PlcRx.Reactive.PlcTypes;
using MQTTnet.Rx.S7Plc.Reactive;
#else
using IoT.Driver.S7PlcRx;
using IoT.Driver.S7PlcRx.PlcTypes;
using MQTTnet.Rx.S7Plc;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
using TUnit.Assertions.Enums;

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies which value changes the S7 batch bridges publish.</summary>
public sealed class S7BatchChangeTests
{
    /// <summary>The MQTT topic that receives the batches.</summary>
    private const string Topic = "s7/batch";

    /// <summary>The first observed variable.</summary>
    private const string FirstVariable = "Speed";

    /// <summary>The second observed variable.</summary>
    private const string SecondVariable = "Flow";

    /// <summary>A value that several updates share.</summary>
    private const int Repeated = 2;

    /// <summary>The last value of the first variable.</summary>
    private const int Last = 3;

    /// <summary>The batches in the order of the changes.</summary>
    private static readonly string[] ExpectedPayloads =
        ["{\"Speed\":1}", "{\"Speed\":2}", "{\"Speed\":2,\"Flow\":2}", "{\"Speed\":3,\"Flow\":2}"];

    /// <summary>Verifies that every change of a variable is published once and with the latest value of the others.</summary>
    /// <param name="resilient">Whether to use a resilient client.</param>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task BatchPublisher_PublishesEveryChangeAsync(bool resilient)
    {
        var first = CreateTag(FirstVariable);
        var second = CreateTag(SecondVariable);
        var foreign = CreateTag("Foreign");
        var mistyped = new Tag(SecondVariable, "DB1.DBD8", typeof(double)) { Value = 1D };
        var empty = new Tag(SecondVariable, "DB1.DBD4", typeof(int)) { Value = null };
        using var values = new TestSignal<Tag?>();
        using var plc = Substitute.For<IRxS7>();
        _ = plc.TagList.Returns([first, second]);
        _ = plc.ObserveAll.Returns(values);
        (Tag? Tag, int Value)[] updates =
        [
            (first, 1), (null, 0), (first, Repeated), (first, Repeated), (foreign, 1), (second, Repeated), (first, Last),
        ];

        var payloads = await BridgePayload.PublishManyAsync(
            resilient,
            client => client.PublishS7PlcTags(Topic, plc, 0, FirstVariable, SecondVariable),
            client => client.PublishS7PlcTags(Topic, plc, 0, FirstVariable, SecondVariable),
            () =>
            {
                values.OnNext(mistyped);
                values.OnNext(empty);
                foreach (var (tag, value) in updates)
                {
                    _ = tag?.Value = value;
                    values.OnNext(tag);
                }
            },
            ExpectedPayloads.Length);

        await Assert.That(payloads).IsEquivalentTo(ExpectedPayloads, CollectionOrdering.Matching);
    }

    /// <summary>Creates an integer tag.</summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The tag.</returns>
    private static Tag CreateTag(string name) => new(name, "DB1.DBD0", typeof(int));
}
