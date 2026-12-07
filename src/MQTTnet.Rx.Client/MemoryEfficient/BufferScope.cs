// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.MemoryEfficient;
#else
namespace MQTTnet.Rx.Client.MemoryEfficient;
#endif

/// <summary>A disposable scope that manages a rented buffer from the <see cref="BufferPool"/>.</summary>
/// <remarks>
/// Use this struct in a using statement or declaration to ensure the buffer is returned to the pool.
/// </remarks>
[System.Diagnostics.DebuggerDisplay("BufferScope: {Buffer}")]
public readonly record struct BufferScope : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="BufferScope"/> struct.</summary>
    public BufferScope() => Buffer = BufferPool.Rent();

    /// <summary>Initializes a new instance of the <see cref="BufferScope"/> struct.</summary>
    /// <param name="minimumLength">The minimum length of the buffer to rent.</param>
    public BufferScope(int minimumLength) => Buffer = BufferPool.Rent(minimumLength);

    /// <summary>Gets the rented buffer.</summary>
    public byte[] Buffer { get; }

    /// <summary>Gets a span over the buffer for efficient access.</summary>
    public Span<byte> Span => Buffer.AsSpan();

    /// <summary>Gets a memory over the buffer for async operations.</summary>
    public Memory<byte> Memory => Buffer.AsMemory();

    /// <summary>Returns the buffer to the pool.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => BufferPool.Return(Buffer);
}
