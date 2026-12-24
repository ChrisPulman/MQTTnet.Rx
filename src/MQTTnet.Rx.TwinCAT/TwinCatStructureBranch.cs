// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.TwinCAT.Reactive;
#else
namespace MQTTnet.Rx.TwinCAT;
#endif

/// <summary>Identifies one table of a structure and its position below the root table.</summary>
/// <param name="table">The table.</param>
/// <param name="parent">The branch that contains the table, or null for the root table.</param>
/// <param name="key">The key of the table in its parent.</param>
internal sealed class TwinCatStructureBranch(HashTableRx table, TwinCatStructureBranch? parent, string key)
{
    /// <summary>Gets the table.</summary>
    internal HashTableRx Table { get; } = table;

    /// <summary>Gets a value indicating whether the root table still contains this table.</summary>
    /// <remarks>A reload replaces the nested tables, and a replaced table keeps its old values.</remarks>
    private bool IsAttached => parent is null || (ReferenceEquals(parent.Table[(object)key], Table) && parent.IsAttached);

    /// <summary>Reads the current value of a member.</summary>
    /// <param name="memberKey">The member key.</param>
    /// <param name="value">Receives the value.</param>
    /// <returns><c>true</c> when the structure contains the member at this moment.</returns>
    internal bool TryGetValue(string memberKey, out object? value)
    {
        value = Table[(object)memberKey];
        if (value is not null)
        {
            return IsAttached;
        }

        if (!Table.ContainsKey(memberKey))
        {
            return false;
        }

        // The member can have been loaded after the first read, so only this read shows that it has no value.
        value = Table[(object)memberKey];
        return IsAttached;
    }
}
