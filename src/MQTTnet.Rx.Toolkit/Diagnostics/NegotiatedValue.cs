// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Describes one setting of a connection.</summary>
/// <param name="Name">The name of the setting.</param>
/// <param name="Client">The value that the client requested or announced.</param>
/// <param name="Broker">The value that the broker answered.</param>
/// <param name="Note">The consequence, or an empty text.</param>
/// <param name="IsDifferent">Whether the broker replaced or restricted the value.</param>
internal sealed record NegotiatedValue(string Name, string Client, string Broker, string Note, bool IsDifferent);
