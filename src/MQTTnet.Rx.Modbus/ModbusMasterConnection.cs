// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Modbus.Reactive;
#else
namespace MQTTnet.Rx.Modbus;
#endif

/// <summary>Follows a Modbus master sequence and holds its current master.</summary>
/// <typeparam name="TMaster">The master type.</typeparam>
/// <remarks>A connection never disposes a master, because the caller or the sequence owns it.</remarks>
internal sealed class ModbusMasterConnection<TMaster> : IDisposable
    where TMaster : class, IModbusMaster
{
    /// <summary>Protects the current master and its result.</summary>
    private readonly Lock _gate = new();

    /// <summary>The subscription to the master sequence.</summary>
    private readonly IDisposable _subscription;

    /// <summary>Completes with the connected master, or with the failure that ended the sequence.</summary>
    private TaskCompletionSource<TMaster> _available = CreateCompletion();

    /// <summary>The connected master.</summary>
    private TMaster? _current;

    /// <summary>Initializes a new instance of the <see cref="ModbusMasterConnection{TMaster}"/> class.</summary>
    /// <param name="modbus">The master sequence to follow.</param>
    /// <param name="previous">The master to use until the sequence emits, unless it is disposed.</param>
    internal ModbusMasterConnection(
        IObservable<(bool Connected, Exception? Error, TMaster? Master)> modbus,
        TMaster? previous)
    {
        if (previous is { IsDisposed: false })
        {
            Update((true, null, previous));
        }

        try
        {
            _subscription = modbus.Subscribe(
                Witness.Create<(bool Connected, Exception? Error, TMaster? Master)>(Update, Fail));
        }
        catch (Exception error)
        {
            _subscription = new CancellingDisposable();
            Fail(error);
        }
    }

    /// <summary>Gets the connected master, or <see langword="null"/> while none is connected.</summary>
    internal TMaster? Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    /// <summary>Gets the failure that ended the master sequence, if any.</summary>
    internal Exception? Error => Available.Exception?.InnerException;

    /// <summary>Gets the current result of the master sequence.</summary>
    private Task<TMaster> Available
    {
        get
        {
            lock (_gate)
            {
                return _available.Task;
            }
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscription.Dispose();

    /// <summary>Waits for a connected master.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The connected master. The task fails when the master sequence fails.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task<TMaster> WaitAsync(CancellationToken cancellationToken) => Available.WaitAsync(cancellationToken);

    /// <summary>Creates an incomplete result whose waiters continue on the thread pool.</summary>
    /// <returns>The incomplete result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static TaskCompletionSource<TMaster> CreateCompletion() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Applies one state of the master sequence.</summary>
    /// <param name="state">The new state.</param>
    private void Update((bool Connected, Exception? Error, TMaster? Master) state)
    {
        lock (_gate)
        {
            var available = GetIncompleteResult();
            _current = state.Connected ? state.Master : null;
            if (_current is not null)
            {
                available.SetResult(_current);
            }
        }
    }

    /// <summary>Records the failure that ended the master sequence.</summary>
    /// <param name="error">The failure.</param>
    private void Fail(Exception error)
    {
        lock (_gate)
        {
            var available = GetIncompleteResult();
            _current = null;
            available.SetException(error);
            _ = available.Task.Exception;
        }
    }

    /// <summary>Gets the result to complete next. An incomplete result is kept, so that its waiters are notified.</summary>
    /// <returns>The incomplete result.</returns>
    private TaskCompletionSource<TMaster> GetIncompleteResult()
    {
        if (_available.Task.IsCompleted)
        {
            _available = CreateCompletion();
        }

        return _available;
    }
}
