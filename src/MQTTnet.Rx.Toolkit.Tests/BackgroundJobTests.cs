// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies long tasks that the user can cancel.</summary>
public sealed class BackgroundJobTests
{
    /// <summary>Checks that only one task runs and that it can be cancelled.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task RunningTaskCanBeCancelledAsync()
    {
        await using var context = CreateContext();
        using var job = new BackgroundJob(context, "Scan", "Start the scan.");
        await Assert.That(job.Status).IsEqualTo("Start the scan.");
        job.Cancel();
        var running = job.RunAsync(WaitAsync);
        await Assert.That(job.IsRunning).IsTrue();
        await Assert.That(job.Status).IsEqualTo("Scan is running.");
        await job.RunAsync(static _ => Task.FromResult("second"));
        await Assert.That(job.IsRunning).IsTrue();
        job.Cancel();
        await running;
        await Assert.That(job.IsRunning).IsFalse();
        await Assert.That(job.Status).IsEqualTo("Scan was cancelled.");
        await Assert.That(context.Log.Entries).IsEmpty();
    }

    /// <summary>Checks that the end of the application cancels the task.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DisposalCancelsTaskAsync()
    {
        await using var context = CreateContext();
        var job = new BackgroundJob(context, "Scan", string.Empty);
        var running = job.RunAsync(WaitAsync);
        job.Dispose();
        await running;
        await Assert.That(job.Status).IsEqualTo("Scan was cancelled.");
    }

    /// <summary>Checks that a task that reacts late to its cancellation still ends after the disposal.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task LateTaskEndsAfterDisposalAsync()
    {
        await using var context = CreateContext();
        var job = new BackgroundJob(context, "Scan", string.Empty);
        var release = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = job.RunAsync(_ => release.Task);
        job.Dispose();
        await Assert.That(job.IsRunning).IsTrue();
        release.SetResult("Finished.");
        await running;
        await Assert.That(job.IsRunning).IsFalse();
        await Assert.That(job.Status).IsEqualTo("Finished.");
    }

    /// <summary>Creates shared services whose UI callbacks run at once.</summary>
    /// <returns>The services.</returns>
    private static ToolkitContext CreateContext() => new(new FakeToolkitSession(), TimeProvider.System, static action => action());

    /// <summary>Waits until the task is cancelled.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>No result.</returns>
    private static async Task<string> WaitAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return string.Empty;
    }
}
