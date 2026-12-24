// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using MQTTnet.Rx.Toolkit.Profiles;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests.Profiles;

/// <summary>Verifies the profile file.</summary>
public sealed class ConnectionProfileStoreTests
{
    /// <summary>The name of a profile that is saved twice.</summary>
    private const string South = "South";

    /// <summary>Checks that saved profiles are read again.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ProfilesSurviveRestartAsync()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "nested", ConnectionProfileStore.FileName);
        var store = new ConnectionProfileStore(path, false);
        await Assert.That(store.Load()).IsEmpty();
        store.Save([Create("North"), Create(South)]);
        store.Save([Create(South), Create("West")]);
        await Assert.That(store.Load().ConvertAll(static profile => profile.Name)).IsEquivalentTo([South, "West"]);
        await Assert.That(Directory.GetFiles(Path.GetDirectoryName(path)!)).Count().IsEqualTo(1);
    }

    /// <summary>Checks that only the user can read a file with Unix permissions, and that Windows does not create one.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnixPermissionsProtectTheFileAsync()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.CreateFilePath(ConnectionProfileStore.FileName);
        var store = new ConnectionProfileStore(path, true);
        if (OperatingSystem.IsWindows())
        {
            await Assert.That(() => store.Save([Create(South)])).ThrowsExactly<PlatformNotSupportedException>();
            await Assert.That(Directory.GetFiles(directory.Path)).IsEmpty();
            return;
        }

        store.Save([Create(South)]);
        await Assert.That(File.GetUnixFileMode(path)).IsEqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    /// <summary>Checks that an unreadable file is kept and does not block later saves.</summary>
    /// <param name="content">The file content.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("{")]
    [Arguments("[]")]
    [Arguments("{}")]
    [Arguments("""{"version":"1","profiles":[]}""")]
    [Arguments("""{"version":1}""")]
    [Arguments("""{"version":2,"profiles":[]}""")]
    [Arguments("""{"version":1,"profiles":[{"host":"a"}]}""")]
    [Arguments("""{"version":1,"profiles":[{"name":"a","host":"b","host":"c"}]}""")]
    public async Task UnreadableFileIsKeptAsync(string content)
    {
        using var directory = new TemporaryDirectory();
        var path = directory.CreateFilePath(ConnectionProfileStore.FileName);
        await File.WriteAllTextAsync(path, content);
        var store = new ConnectionProfileStore(path, false);
        await Assert.That(store.Load).Throws<JsonException>().WithMessageContaining(path + ConnectionProfileStore.BackupSuffix);
        await Assert.That(await File.ReadAllTextAsync(path + ConnectionProfileStore.BackupSuffix)).IsEqualTo(content);
        await Assert.That(store.Load()).IsEmpty();
        store.Save([Create("New")]);
        await Assert.That(store.Load()).Count().IsEqualTo(1);
    }

    /// <summary>Checks that a failed write leaves the previous file unchanged.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailedWriteKeepsPreviousFileAsync()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.CreateFilePath(ConnectionProfileStore.FileName);
        var store = new ConnectionProfileStore(path, false);
        store.Save([Create("Old")]);
        _ = Directory.CreateDirectory($"{path}.tmp");
        await Assert.That(() => store.Save([Create("New")])).Throws<UnauthorizedAccessException>();
        await Assert.That(store.Load()[0].Name).IsEqualTo("Old");
    }

    /// <summary>Creates a profile with default settings.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The profile.</returns>
    private static ConnectionProfile Create(string name)
    {
        using var connection = new ConnectionOptionsViewModel();
        return ConnectionProfile.Capture(name, new(connection, new()));
    }
}
