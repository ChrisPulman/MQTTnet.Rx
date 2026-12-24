// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if TWINCAT_TESTS
using MQTTnet.Rx.Client.Tests.Helpers;
using NSubstitute;
#if REACTIVE_SHIM
using CP.Collections.Reactive;
using IoT.Driver.TwinCATRx.Reactive;
using MQTTnet.Rx.TwinCAT.Reactive;
using ISettings = IoT.Driver.TwinCATRx.Core.Reactive.ISettings;
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using CP.Collections;
using IoT.Driver.TwinCATRx;
using MQTTnet.Rx.TwinCAT;
using ISettings = IoT.Driver.TwinCATRx.Core.ISettings;
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies deterministic cancellation and late-callback resource cleanup.</summary>
public sealed class TwinCatStructureLifetimeTests
{
    /// <summary>Stores the maximum wait for a simulated connection operation.</summary>
    private const int TimeoutSeconds = 30;

    /// <summary>Verifies cancellation during a synchronous ADS connect defers disposal until it returns.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisposeDuringConnectDefersAdsDisposalUntilConnectReturnsAsync()
    {
        using var connectRelease = new ManualResetEventSlim();
        using var errors = new TestSignal<Exception>();
        using var mqtt = new MockMqttClient();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ads = Substitute.For<IRxTcAdsClient>();
        _ = ads.ErrorReceived.Returns(errors);
        ads.When(static client => client.Connect(Arg.Any<ISettings>())).Do(call =>
        {
            _ = entered.TrySetResult();
            if (!connectRelease.Wait(TimeSpan.FromSeconds(TimeoutSeconds)))
            {
                throw new TimeoutException("The test did not release the simulated ADS connection.");
            }
        });
        ads.When(static client => client.Dispose()).Do(call => { _ = disposed.TrySetResult(); });
        var bridge = Signal.Emit<IMqttClient>(mqtt).PublishTcStructure(CreateOptions(), () => ads);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(TimeoutSeconds));
            errors.OnNext(new InvalidOperationException("Simulated ADS diagnostic without a callback."));
            bridge.Dispose();
            await Assert.That(disposed.Task.IsCompleted).IsFalse();
        }
        finally
        {
            connectRelease.Set();
        }

        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(TimeoutSeconds));
        await Assert.That(disposed.Task.IsCompletedSuccessfully).IsTrue();
    }

    /// <summary>Verifies late resources and callbacks cannot restart an already disposed bridge.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisposedBridgeRejectsLateResourcesAndReadinessCallbacksAsync()
    {
        using var errors = new TestSignal<Exception>();
        var adsDisposed = false;
        var published = false;
        var ads = Substitute.For<IRxTcAdsClient>();
        ads.When(static client => client.Dispose()).Do(_ => adsDisposed = true);
        using var errorLease = new TrackingDisposable();
        using var readyLease = new TrackingDisposable();
        using var table = new HashTableRx(useUpperCase: false);
        var bridge = CreateUnstartedBridge(CreateOptions(), () => ads, _ =>
        {
            published = true;
            return new TrackingDisposable();
        });
        bridge.Dispose();

        await Assert.That(() => bridge.StoreAdsClient(ads, errorLease))
            .Throws<OperationCanceledException>();
        await Assert.That(errorLease.Disposed).IsTrue();
        await Assert.That(adsDisposed).IsTrue();
        await Assert.That(bridge.StoreStructure(table, readyLease) is false).IsTrue();
        await Assert.That(readyLease.Disposed).IsTrue();
        bridge.PublishLinkedStructure(table);
        bridge.ConnectAndPublish();
        await Assert.That(published).IsFalse();
    }

    /// <summary>Verifies a publication acquired concurrently with disposal is itself disposed.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PublicationReturnedAfterDisposalIsReleasedAsync()
    {
        using var ads = new InMemoryAdsClient();
        using var table = new HashTableRx(useUpperCase: false);
        var publication = new TrackingDisposable();
        TwinCatStructureBridgeExtensions.TwinCatStructureOwnedBridge? bridge = null;
        bridge = CreateUnstartedBridge(CreateOptions(), () => ads, _ =>
        {
            bridge?.Dispose();
            return publication;
        });
        using (bridge)
        {
            bridge.PublishLinkedStructure(table);
            await Assert.That(publication.Disposed).IsTrue();
        }
    }

    /// <summary>Verifies disposal while obtaining the ADS stream prevents the explicit initial read.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisposalDuringStructureLinkPreventsInitialReadAsync()
    {
        var ads = Substitute.For<IRxTcAdsClient>();
        var readStarted = false;
        ads.When(static client => client.Read(Arg.Any<string>())).Do(_ => readStarted = true);
        var bridge = CreateUnstartedBridge(CreateOptions(), () => ads, static _ => new TrackingDisposable());
        _ = ads.DataReceived.Returns(call =>
        {
            bridge.Dispose();
            return Signal.Empty<(string Variable, object? Data, string? Id)>();
        });

        bridge.LinkStructure(ads);
        await Assert.That(readStarted).IsFalse();
    }

    /// <summary>Verifies failed structure creation has a descriptive error before any read starts.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingAdsClientCannotProduceALinkedStructureAsync()
    {
        using var ads = new InMemoryAdsClient();
        using var bridge = CreateUnstartedBridge(CreateOptions(), () => ads, static _ => new TrackingDisposable());
        await Assert.That(() => bridge.LinkStructure(null!))
            .Throws<InvalidOperationException>();
    }

    /// <summary>Verifies a table is not released while the publication of the linked structure starts.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisposalWhilePublicationStartsKeepsTheTableUntilItIsReleasedAsync()
    {
        using var ads = new InMemoryAdsClient();
        using var table = new HashTableRx(useUpperCase: false);
        using var readiness = new TrackingDisposable();
        var publication = new TrackingDisposable();
        var failures = new List<Exception>();
        var options = CreateOptions();
        options.ErrorHandler = failures.Add;
        TwinCatStructureBridgeExtensions.TwinCatStructureOwnedBridge? bridge = null;
        bridge = CreateUnstartedBridge(options, () => ads, linked =>
        {
            bridge?.Dispose();
            using var messages = linked.ObserveTcStructureMessages(options).Subscribe(static _ => { }, failures.Add);
            return publication;
        });
        using (bridge)
        {
            _ = bridge.StoreStructure(table, readiness);
            bridge.PublishLinkedStructure(table);
        }

        await Assert.That(failures).IsEmpty();
        await Assert.That(publication.Disposed).IsTrue();
        await Assert.That(table.IsDisposed).IsTrue();
    }

    /// <summary>Verifies the linked callback can dispose the bridge and no publication starts afterwards.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisposalInTheLinkedCallbackStartsNoPublicationAsync()
    {
        using var ads = new InMemoryAdsClient();
        using var table = new HashTableRx(useUpperCase: false);
        using var readiness = new TrackingDisposable();
        var published = false;
        TwinCatStructureBridgeExtensions.TwinCatStructureOwnedBridge? bridge = null;
        var options = CreateOptions();
        options.StructureLinked = _ => bridge?.Dispose();
        bridge = CreateUnstartedBridge(options, () => ads, _ =>
        {
            published = true;
            return new TrackingDisposable();
        });
        using (bridge)
        {
            _ = bridge.StoreStructure(table, readiness);
            bridge.PublishLinkedStructure(table);
        }

        await Assert.That(published).IsFalse();
        await Assert.That(table.IsDisposed).IsTrue();
    }

    /// <summary>Verifies a publication that cannot start is reported and does not end the thread that linked the structure.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailedPublicationStartIsReportedUnlessTheBridgeIsDisposedAsync()
    {
        using var ads = new InMemoryAdsClient();
        using var table = new HashTableRx(useUpperCase: false);
        var failure = new InvalidOperationException("Simulated publication failure.");
        var failures = new List<Exception>();
        var options = CreateOptions();
        options.ErrorHandler = failures.Add;
        var disposing = false;
        TwinCatStructureBridgeExtensions.TwinCatStructureOwnedBridge? bridge = null;
        bridge = CreateUnstartedBridge(options, () => ads, _ =>
        {
            if (disposing)
            {
                bridge?.Dispose();
            }

            throw failure;
        });
        using (bridge)
        {
            bridge.PublishLinkedStructure(table);
            disposing = true;
            bridge.PublishLinkedStructure(table);
        }

        await Assert.That(failures).Count().IsEqualTo(1);
        await Assert.That(failures[0]).IsSameReferenceAs(failure);
    }

    /// <summary>Verifies optional setup-error handling does not make connection failures escape the worker.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SetupFailureWithoutErrorHandlerTerminatesNormallyAsync()
    {
        using var bridge = CreateUnstartedBridge(
            CreateOptions(),
            static () => throw new InvalidOperationException("Simulated ADS factory failure."),
            static _ => new TrackingDisposable());
        bridge.ConnectAndPublish();
    }

    /// <summary>Verifies cleanup can wait for a readiness callback without retaining the callback's bridge lock.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisposeAllowsPendingReadinessCallbackToFinishAsync()
    {
        using var release = new ManualResetEventSlim();
        using var callbackFinished = new ManualResetEventSlim();
        using var ads = new InMemoryAdsClient();
        using var table = new HashTableRx(useUpperCase: false);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publication = new TrackingDisposable();
        var readiness = Substitute.For<IDisposable>();
        readiness.When(static lease => lease.Dispose()).Do(_ =>
        {
            release.Set();
            if (!callbackFinished.Wait(TimeSpan.FromSeconds(TimeoutSeconds)))
            {
                throw new TimeoutException("The readiness callback could not finish during disposal.");
            }
        });
        using var bridge = CreateUnstartedBridge(CreateOptions(), () => ads, _ =>
        {
            entered.SetResult();
            return release.Wait(TimeSpan.FromSeconds(TimeoutSeconds))
                ? publication
                : throw new TimeoutException("The readiness callback was not released.");
        });
        _ = bridge.StoreStructure(table, readiness);
        var callback = Task.Run(() =>
        {
            try
            {
                bridge.PublishLinkedStructure(table);
            }
            finally
            {
                callbackFinished.Set();
            }
        });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(TimeoutSeconds));
        await Task.Run(bridge.Dispose).WaitAsync(TimeSpan.FromSeconds(TimeoutSeconds));
        await callback.WaitAsync(TimeSpan.FromSeconds(TimeoutSeconds));
        await Assert.That(publication.Disposed).IsTrue();
    }

    /// <summary>Verifies the underlying publication lifetime independently guards repeated terminal transitions.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task PublicationStateErrorsOnceAndDisposesChangeLeaseOnceAsync()
    {
        var errors = 0;
        var disposals = 0;
        var observer = Substitute.For<IObserver<(string Topic, string Payload)>>();
        observer.When(static target => target.OnError(Arg.Any<Exception>())).Do(_ => errors++);
        var changes = Substitute.For<IDisposable>();
        changes.When(static target => target.Dispose()).Do(_ => disposals++);
        var state = new TwinCatStructureBridgeExtensions.TwinCatStructurePublicationState(observer);
        state.TryError(new InvalidOperationException("first"));
        state.TryError(new InvalidOperationException("second"));
        var lease = new TwinCatStructureBridgeExtensions.TwinCatStructureSubscription(state, changes, null);
        lease.Dispose();
        lease.Dispose();
        await Assert.That(errors).IsEqualTo(1);
        await Assert.That(disposals).IsEqualTo(1);
    }

    /// <summary>Creates the test connection settings.</summary>
    /// <returns>The bridge settings.</returns>
    private static TwinCatStructureOptions CreateOptions() => new() { AmsNetId = "127.0.0.1.1.1", PlcVariable = "GVL.Rig", TopicPrefix = "lifetime/rig", };

    /// <summary>Creates a worker without scheduling startup so late-callback states can be exercised deterministically.</summary>
    /// <param name="options">The connection settings.</param>
    /// <param name="adsFactory">The ADS factory.</param>
    /// <param name="publishFactory">The publication factory.</param>
    /// <returns>The owned worker.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static TwinCatStructureBridgeExtensions.TwinCatStructureOwnedBridge CreateUnstartedBridge(
        TwinCatStructureOptions options,
        Func<IRxTcAdsClient> adsFactory,
        Func<HashTableRx, IDisposable> publishFactory) => new(options, adsFactory, publishFactory);

    /// <summary>Records whether a late subscription lease is released.</summary>
    private sealed class TrackingDisposable : IDisposable
    {
        /// <summary>Gets whether the lease was released.</summary>
        public bool Disposed { get; private set; }

        /// <inheritdoc/>
        public void Dispose() => Disposed = true;
    }
}
#endif
