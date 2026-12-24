// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using NSubstitute;
#if REACTIVE_SHIM
using IoT.Driver.TwinCATRx.Core.Reactive;
using IoT.Driver.TwinCATRx.Reactive;
using TwinCatCoreExtensions = IoT.Driver.TwinCATRx.Core.Reactive.TwinCatRxExtensions;
#else
using IoT.Driver.TwinCATRx;
using IoT.Driver.TwinCATRx.Core;
using TwinCatCoreExtensions = IoT.Driver.TwinCATRx.Core.TwinCatRxExtensions;
#endif

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Simulates a PLC with one structure whose reads are answered by the test.</summary>
[System.Diagnostics.DebuggerDisplay("ManualTwinCatPlc: {Value}")]
internal sealed class ManualTwinCatPlc : IDisposable
{
    /// <summary>The logical tag of the first member.</summary>
    internal const string FirstTagName = "Rig.First";

    /// <summary>The logical tag of the second member.</summary>
    internal const string SecondTagName = "Rig.Second";

    /// <summary>The ADS symbol of the structure.</summary>
    private const string StructureVariable = ".Rig";

    /// <summary>The position of the correlation identifier in a write call.</summary>
    private const int WriteIdArgument = 2;

    /// <summary>Publishes read responses.</summary>
    private readonly TestSignal<(string Variable, object? Data, string? Id)> _data = new();

    /// <summary>Publishes write responses.</summary>
    private readonly TestSignal<string?> _writeResponses = new();

    /// <summary>Stores the correlation identifiers of the requested reads.</summary>
    private readonly Channel<string> _reads = System.Threading.Channels.Channel.CreateUnbounded<string>();

    /// <summary>Stores every written structure.</summary>
    private readonly Channel<Rig> _writes = System.Threading.Channels.Channel.CreateUnbounded<Rig>();

    /// <summary>The simulated ADS client.</summary>
    private readonly IRxTcAdsClient _client = Substitute.For<IRxTcAdsClient>();

    /// <summary>Initializes a new instance of the <see cref="ManualTwinCatPlc"/> class.</summary>
    internal ManualTwinCatPlc()
    {
        var settings = new Settings { AdsAddress = "manual", SettingsId = "manual" };
        TwinCatCoreExtensions.AddNotification(settings, StructureVariable);
        _ = _client.Settings.Returns(settings);
        _ = _client.DataReceived.Returns(_data);
        _ = _client.OnWrite.Returns(_writeResponses);
        _client.When(static client => client.Read(Arg.Any<string>(), Arg.Any<string?>()))
            .Do(call => _ = _reads.Writer.TryWrite(call.ArgAt<string>(1)));
        _client.When(static client => client.Write(Arg.Any<string>(), Arg.Any<object>(), Arg.Any<string?>()))
            .Do(call => Store((Rig)call.ArgAt<object>(1), call.ArgAt<string>(WriteIdArgument)));
    }

    /// <summary>Gets the number of reads the test has not taken yet.</summary>
    internal int PendingReads => _reads.Reader.Count;

    /// <summary>Gets the stored structure.</summary>
    internal Rig Value { get; private set; } = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        _data.Dispose();
        _writeResponses.Dispose();
        _client.Dispose();
    }

    /// <summary>Creates a logical-tag client for the structure members.</summary>
    /// <returns>The logical-tag client.</returns>
    internal TwinCatLogicalTagClient CreateLogicalTags()
    {
        var tags = new TwinCatLogicalTagClient(_client);
        _ = tags.CreateTag(FirstTagName, $"{StructureVariable}.{nameof(Rig.First)}", "Int32");
        _ = tags.CreateTag(SecondTagName, $"{StructureVariable}.{nameof(Rig.Second)}", "Int32");
        return tags;
    }

    /// <summary>Waits for the next requested read.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The correlation identifier of the read.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ValueTask<string> NextReadAsync(CancellationToken cancellationToken) => _reads.Reader.ReadAsync(cancellationToken);

    /// <summary>Waits for the next confirmed write.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The written structure.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ValueTask<Rig> NextWriteAsync(CancellationToken cancellationToken) => _writes.Reader.ReadAsync(cancellationToken);

    /// <summary>Answers a read with the current structure.</summary>
    /// <param name="id">The correlation identifier of the read.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Answer(string id) => _data.OnNext((StructureVariable, Value with { }, id));

    /// <summary>Stores a written structure and confirms the write.</summary>
    /// <param name="value">The written structure.</param>
    /// <param name="id">The correlation identifier of the write.</param>
    private void Store(Rig value, string id)
    {
        Value = value with { };
        _ = _writes.Writer.TryWrite(Value);
        _writeResponses.OnNext($"Success,{id}");
    }

    /// <summary>Provides the members of the simulated structure.</summary>
    internal sealed record Rig
    {
        /// <summary>Gets the first member.</summary>
        public int First { get; init; }

        /// <summary>Gets the second member.</summary>
        public int Second { get; init; }
    }
}
#endif
