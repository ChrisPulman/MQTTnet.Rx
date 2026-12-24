// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Profiles;

/// <summary>Groups the editors whose values belong to a connection profile.</summary>
/// <param name="Connection">The connection editor.</param>
/// <param name="Subscription">The subscription editor.</param>
internal sealed record ProfileEditors(ConnectionOptionsViewModel Connection, SubscriptionViewModel Subscription);
