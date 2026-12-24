// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Profiles;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.ViewModels;
using ReactiveUI.Primitives;

namespace MQTTnet.Rx.Toolkit.Tests.Profiles;

/// <summary>Verifies saving, loading and exchanging profiles in the workspace.</summary>
public sealed class ConnectionProfilesViewModelTests
{
    /// <summary>The first profile name.</summary>
    private const string North = "North";

    /// <summary>The second profile name.</summary>
    private const string South = "South";

    /// <summary>The password that must stay out of files.</summary>
    private const string Password = "p4ss";

    /// <summary>Checks that an engineer can switch between saved brokers.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ProfilesSwitchBetweenBrokersAsync()
    {
        await using var host = new ToolkitModelHost();
        var model = host.Model;
        var profiles = model.Profiles;
        await Assert.That(profiles.Names).IsEmpty();
        await SaveAsync(model, South, "south.example");
        model.Connection.Password = Password;
        model.Subscription.TopicFilter = "north/#";
        await SaveAsync(model, $" {North} ", "north.example");
        await Assert.That(profiles.Message).IsEqualTo($"Saved '{North}'. Not included: MQTT password.");
        await Assert.That(profiles.Names).IsEquivalentTo([North, South]);
        await Assert.That(profiles.SelectedName).IsEqualTo(North);
        profiles.SelectedName = South;
        await Assert.That(profiles.Name).IsEqualTo(South);
        await profiles.LoadCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo($"Loaded '{South}'. Connect to use it.");
        await Assert.That(model.Connection.Host).IsEqualTo("south.example");
        await Assert.That(model.Connection.Password).IsEmpty();
        await Assert.That(model.Subscription.TopicFilter).IsEqualTo("#");
        profiles.SelectedName = North;
        await profiles.LoadCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo($"Loaded '{North}'. Connect to use it. Not included: MQTT password.");
        await Assert.That(model.Subscription.TopicFilter).IsEqualTo("north/#");
        await Assert.That(await File.ReadAllTextAsync(GetPath(host))).DoesNotContain(Password);
        using var context = new ConnectionOptionsViewModel();
        var reopened = new ConnectionProfilesViewModel(model.Log, new(GetPath(host), false), () => new(context, new()));
        await Assert.That(reopened.Names).IsEquivalentTo([North, South]);
    }

    /// <summary>Checks that a save with the same name replaces the profile and keeps secrets after consent.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ConsentStoresSecretsAsync()
    {
        await using var host = new ToolkitModelHost();
        var model = host.Model;
        var profiles = model.Profiles;
        await SaveAsync(model, North, "old.example");
        model.Connection.Password = Password;
        profiles.IncludeSecrets = true;
        await SaveAsync(model, North.ToLowerInvariant(), "new.example");
        await Assert.That(profiles.Names).IsEquivalentTo([North.ToLowerInvariant()]);
        model.Connection.Password = string.Empty;
        await profiles.LoadCommand.Execute().FirstAsync();
        await Assert.That(model.Connection.Password).IsEqualTo(Password);
        await Assert.That(model.Connection.Host).IsEqualTo("new.example");
    }

    /// <summary>Checks that commands without a selection or a name explain what is missing.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingInputIsExplainedAsync()
    {
        await using var host = new ToolkitModelHost();
        var profiles = host.Model.Profiles;
        await profiles.SaveCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo("Enter a name for the profile first.");
        await profiles.LoadCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo("Select a profile first.");
        profiles.Message = string.Empty;
        await profiles.DeleteCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo("Select a profile first.");
        await profiles.ExportCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo("Select a saved profile first.");
        await profiles.ImportCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo("Nothing was imported.");
        await SaveAsync(host.Model, North, North);
        await profiles.ExportCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo("Nothing was exported.");
        await profiles.DeleteCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo($"Deleted '{North}'. The settings below did not change.");
        await Assert.That(profiles.Names).IsEmpty();
        await Assert.That(profiles.SelectedName).IsNull();
    }

    /// <summary>Checks that profiles can be exchanged between computers without secrets.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ExportedProfileCanBeImportedAsync()
    {
        await using var host = new ToolkitModelHost();
        using var directory = new TemporaryDirectory();
        var model = host.Model;
        var profiles = model.Profiles;
        var file = directory.CreateFilePath("exchange.json");
        List<string?> suggestions = [];
        profiles.PickFile = suggestion =>
        {
            suggestions.Add(suggestion);
            return Task.FromResult<string?>(file);
        };
        model.Connection.Password = Password;
        profiles.IncludeSecrets = true;
        await SaveAsync(model, North, "north.example");
        profiles.IncludeSecrets = false;
        await profiles.ExportCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo($"Exported '{North}' to {file}. Not included: MQTT password.");
        await Assert.That(await File.ReadAllTextAsync(file)).DoesNotContain(Password);
        await profiles.ImportCommand.Execute().FirstAsync();
        await profiles.ImportCommand.Execute().FirstAsync();
        await Assert.That(suggestions).IsEquivalentTo([$"{North}.json", null, null]);
        await Assert.That(profiles.Names).IsEquivalentTo([North, "North (2)", "North (3)"]);
        await Assert.That(profiles.SelectedName).IsEqualTo("North (3)");
        await Assert.That(profiles.Message).IsEqualTo("Imported: North (3). Not included: MQTT password.");
        await File.WriteAllTextAsync(file, """{"version":1,"profiles":[{"name":"Edited","port":"high"}]}""");
        await profiles.ImportCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo("Imported: Edited. Unusable values were replaced by defaults: port.");
        await File.WriteAllTextAsync(file, """{"version":1,"profiles":[]}""");
        await profiles.ImportCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).IsEqualTo("The file contains no profiles.");
    }

    /// <summary>Checks that a failure is shown and logged and that an import does not damage the selected file.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task FailureIsShownAndLoggedAsync()
    {
        await using var host = new ToolkitModelHost();
        _ = Directory.CreateDirectory(Path.GetDirectoryName(host.LayoutPath)!);
        await File.WriteAllTextAsync(GetPath(host), "broken");
        var profiles = host.Model.Profiles;
        await Assert.That(profiles.Message).StartsWith("Reading the profiles failed: ");
        await Assert.That(host.FindLog(ConnectionProfilesViewModel.LogSource)).IsEquivalentTo([profiles.Message]);
        using var directory = new TemporaryDirectory();
        var file = directory.CreateFilePath("other.txt");
        await File.WriteAllTextAsync(file, "text");
        profiles.PickFile = _ => Task.FromResult<string?>(file);
        await profiles.ImportCommand.Execute().FirstAsync();
        await Assert.That(profiles.Message).StartsWith("Importing the file failed: ");
        await Assert.That(await File.ReadAllTextAsync(file)).IsEqualTo("text");
    }

    /// <summary>Gets the profile file of a test workspace.</summary>
    /// <param name="host">The workspace.</param>
    /// <returns>The path.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string GetPath(ToolkitModelHost host) =>
        Path.Combine(Path.GetDirectoryName(host.LayoutPath)!, ConnectionProfileStore.FileName);

    /// <summary>Saves the current settings with another host.</summary>
    /// <param name="model">The workspace.</param>
    /// <param name="name">The profile name.</param>
    /// <param name="host">The broker host.</param>
    /// <returns>The asynchronous command.</returns>
    private static async Task SaveAsync(MainWindowViewModel model, string name, string host)
    {
        model.Connection.Host = host;
        model.Profiles.Name = name;
        await model.Profiles.SaveCommand.Execute().FirstAsync();
    }
}
