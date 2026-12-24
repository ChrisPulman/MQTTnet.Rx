// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive.ResilientClient.Internal;
#else
namespace MQTTnet.Rx.Client.ResilientClient.Internal;
#endif

/// <summary>Describes the outcome of one attempt to publish a queued message.</summary>
/// <param name="Outcome">What happens to the message.</param>
/// <param name="Exception">The failure, if any.</param>
/// <param name="Result">The answer of the server, if any.</param>
internal readonly record struct PublishAttempt(PublishOutcome Outcome, Exception? Exception, MqttClientPublishResult? Result);
