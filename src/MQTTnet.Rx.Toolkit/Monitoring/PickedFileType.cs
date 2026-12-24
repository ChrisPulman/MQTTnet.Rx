// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Monitoring;

/// <summary>A type of files offered in a file dialog.</summary>
/// <param name="Name">The name shown to the user.</param>
/// <param name="Extension">The file name extension without the dot.</param>
internal sealed record PickedFileType(string Name, string Extension);
