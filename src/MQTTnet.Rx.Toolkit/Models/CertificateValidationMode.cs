// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Models;

/// <summary>Identifies how MQTT TLS certificate validation is handled.</summary>
internal enum CertificateValidationMode
{
    /// <summary>Use MQTTnet and platform default certificate validation.</summary>
    System = 0,

    /// <summary>Use a pinned server certificate thumbprint.</summary>
    PinnedThumbprint = 1,

    /// <summary>Accept every server certificate.</summary>
    AllowAll = 2,

    /// <summary>Reject every server certificate.</summary>
    RejectAll = 3,

    /// <summary>Use an injected validation callback.</summary>
    Callback = 4,
}
