// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace MQTTnet.Rx.Toolkit.Hosting;

/// <summary>Holds the user name and the password that every client of the embedded broker must send.</summary>
/// <param name="UserName">The user name.</param>
/// <param name="Password">The password.</param>
internal sealed record BrokerCredentials(string UserName, string Password)
{
    /// <summary>Describes the credentials without the password, because this text can appear in a log.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => $"{nameof(BrokerCredentials)} {{ UserName = {UserName}, Password = *** }}";

    /// <summary>Determines whether a client sent these credentials.</summary>
    /// <param name="userName">The user name of the client.</param>
    /// <param name="password">The password of the client.</param>
    /// <returns><see langword="true"/> when both values match.</returns>
    internal bool Accepts(string? userName, byte[]? password)
    {
        // Both values are always compared, so that the time of the answer does not reveal which one is wrong.
        var isUserKnown = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(userName ?? string.Empty), Encoding.UTF8.GetBytes(UserName));
        var isPasswordValid = CryptographicOperations.FixedTimeEquals(password ?? [], Encoding.UTF8.GetBytes(Password));
        return isUserKnown && isPasswordValid;
    }
}
