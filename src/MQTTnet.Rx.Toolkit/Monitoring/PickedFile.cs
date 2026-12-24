// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>A file chosen by the user.</summary>
/// <param name="Name">The file name.</param>
/// <param name="OpenAsync">Opens the file for the purpose of the dialog. Writing replaces the previous content.</param>
internal sealed record PickedFile(string Name, Func<Task<Stream>> OpenAsync);
