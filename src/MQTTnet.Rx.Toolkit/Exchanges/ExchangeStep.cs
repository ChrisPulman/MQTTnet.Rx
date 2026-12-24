// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Exchanges;

/// <summary>Describes one packet of an exchange.</summary>
/// <param name="Time">The time since the start of the exchange.</param>
/// <param name="Text">The packet with its sender and its reason code.</param>
internal sealed record ExchangeStep(string Time, string Text);
