// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Gets the credentials from a callback for each connection.</summary>
/// <param name="provider">Gets the user name and the password.</param>
/// <remarks>MQTTnet reads the user name and then the password on one thread for each connection attempt, so both come
/// from one call.</remarks>
internal sealed class DelegateMqttClientCredentialsProvider(
    Func<MqttClientOptions, (string UserName, byte[]? Password)> provider) : IMqttClientCredentialsProvider
{
    /// <summary>The credentials of the connection attempt that the current thread prepares.</summary>
    [ThreadStatic]
    private static (DelegateMqttClientCredentialsProvider Owner, byte[]? Password)? _current;

    /// <inheritdoc/>
    public string GetUserName(MqttClientOptions clientOptions)
    {
        var (userName, password) = provider(clientOptions);
        _current = (this, password);
        return userName;
    }

    /// <inheritdoc/>
    public byte[]? GetPassword(MqttClientOptions clientOptions)
    {
        var current = _current;
        _current = null;
        return current is { } credentials && ReferenceEquals(credentials.Owner, this)
            ? credentials.Password
            : provider(clientOptions).Password;
    }
}
