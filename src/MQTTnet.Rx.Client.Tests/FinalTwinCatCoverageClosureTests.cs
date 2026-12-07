// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
#if REACTIVE_SHIM
using TwinCatCreateExtensions = MQTTnet.Rx.TwinCAT.Reactive.CreateExtensions;
#else
using TwinCatCreateExtensions = MQTTnet.Rx.TwinCAT.CreateExtensions;
#endif
namespace MQTTnet.Rx.Client.Tests;

/// <summary>Closes conversion and null-guard coverage for the TwinCAT bridge.</summary>
public sealed class FinalTwinCatCoverageClosureTests
{
    /// <summary>The representative PLC value used by conversion tests.</summary>
    private const int ExpectedValue = 42;

    /// <summary>Verifies that observed TwinCAT values retain their requested runtime type.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ConvertObservedValue_ReturnsTypedNonNullValueAsync()
    {
        var result = TwinCatCreateExtensions.ConvertObservedValue<int>(ExpectedValue);

        await Assert.That(result).IsEqualTo(ExpectedValue);
    }

    /// <summary>Verifies that an observed null TwinCAT value has a descriptive failure.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ConvertObservedValue_RejectsNullAsync()
    {
        var exception = await Assert.That(static () => TwinCatCreateExtensions.ConvertObservedValue<string?>(null))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message)
            .IsEqualTo("The observed TwinCAT value cannot be null.");
    }

    /// <summary>Verifies that non-null TwinCAT values become MQTT payload text.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ConvertPayloadToString_ReturnsPayloadTextAsync()
    {
        var result = TwinCatCreateExtensions.ConvertPayloadToString(ExpectedValue);

        await Assert.That(result).IsEqualTo("42");
    }

    /// <summary>Verifies that null TwinCAT values are rejected before becoming MQTT payload text.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ConvertPayloadToString_RejectsNullAsync()
    {
        var exception = await Assert.That(static () => TwinCatCreateExtensions.ConvertPayloadToString<string?>(null))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message)
            .IsEqualTo("The observed TwinCAT value cannot be null.");
    }

    /// <summary>Verifies that a converted payload value is retained for a TwinCAT write.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RequireWriteValue_ReturnsNonNullValueAsync()
    {
        var result = TwinCatCreateExtensions.RequireWriteValue(ExpectedValue);

        await Assert.That(result).IsEqualTo(ExpectedValue);
    }

    /// <summary>Verifies that a null payload conversion result cannot be written to TwinCAT.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task RequireWriteValue_RejectsNullAsync()
    {
        var exception = await Assert.That(static () => TwinCatCreateExtensions.RequireWriteValue<string?>(null))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message)
            .IsEqualTo("The converted TwinCAT value cannot be null.");
    }
}
#endif
