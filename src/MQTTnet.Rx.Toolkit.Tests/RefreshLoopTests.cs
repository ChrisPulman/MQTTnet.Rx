// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.Hosting;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;

namespace MQTTnet.Rx.Toolkit.Tests;

/// <summary>Verifies the repeated updates of the broker monitor.</summary>
public sealed class RefreshLoopTests
{
    /// <summary>The upper limit of a test.</summary>
    private const int TestTimeoutMilliseconds = 60_000;

    /// <summary>The time between two runs.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(3);

    /// <summary>Checks that the action runs after each pause and on request, also after a failure.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task RunsAfterPauseAndOnRequestAsync(CancellationToken cancellationToken)
    {
        const int second = 2;
        var clock = new ManualTimeProvider();
        using var runs = new Recording<int>();
        using var failures = new Recording<Exception>();
        var error = new InvalidOperationException("first");
        var count = 0;
        var loop = new RefreshLoop(clock, Pause, _ => RunAsync(), failures.Add);
        clock.Advance(Pause);
        _ = await runs.WaitForAsync(static run => run == 1, cancellationToken);
        await Assert.That(await failures.WaitForAsync(static _ => true, cancellationToken)).IsSameReferenceAs(error);
        await clock.WaitForTimerAsync(Pause, cancellationToken);
        clock.Advance(Pause);
        _ = await runs.WaitForAsync(static run => run == second, cancellationToken);
        loop.Request();
        _ = await runs.WaitForAsync(static run => run > second, cancellationToken);
        loop.Dispose();
        await loop.Completion.WaitAsync(cancellationToken);
        await Assert.That(loop.Completion.IsCompletedSuccessfully).IsTrue();
        await Assert.That(failures.Items).Count().IsEqualTo(1);

        Task RunAsync()
        {
            count++;
            runs.Add(count);
            return count == 1 ? Task.FromException(error) : Task.CompletedTask;
        }
    }

    /// <summary>Checks that the end of the loop is no failure, whatever the interrupted action throws.</summary>
    /// <param name="cancellationToken">Ends the test.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Timeout(TestTimeoutMilliseconds)]
    public async Task DisposalInterruptsActionAsync(CancellationToken cancellationToken)
    {
        using var failures = new Recording<Exception>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loop = new RefreshLoop(
            new ManualTimeProvider(),
            Pause,
            _ =>
            {
                started.SetResult();
                return release.Task;
            },
            failures.Add);
        loop.Request();
        await started.Task.WaitAsync(cancellationToken);
        loop.Dispose();
        release.SetException(new InvalidOperationException("stopped"));
        await loop.Completion.WaitAsync(cancellationToken);
        await Assert.That(failures.Items).IsEmpty();
    }
}
