// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>A device value whose type is defined by an application.</summary>
/// <param name="Name">The recipe name.</param>
/// <param name="Steps">The step durations.</param>
[System.Diagnostics.DebuggerDisplay("RecipeValue: {Name}")]
public sealed record RecipeValue(string Name, int[] Steps);
