// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Provides JSON metadata for application types in tests.</summary>
[JsonSerializable(typeof(RecipeValue))]
internal sealed partial class RecipeJsonContext : JsonSerializerContext;
