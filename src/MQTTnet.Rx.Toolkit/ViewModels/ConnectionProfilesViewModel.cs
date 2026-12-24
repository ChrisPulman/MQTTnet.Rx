// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using MQTTnet.Rx.Toolkit.Models;
using MQTTnet.Rx.Toolkit.Profiles;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Saves, loads and exchanges named connection settings.</summary>
internal sealed partial class ConnectionProfilesViewModel : ViewModelBase
{
    /// <summary>The log source.</summary>
    internal const string LogSource = "Profiles";

    /// <summary>Finds the current editors.</summary>
    private readonly Func<ProfileEditors> _getEditors;

    /// <summary>Receives the results.</summary>
    private readonly LogViewModel _log;

    /// <summary>Stores the profile file.</summary>
    private readonly ConnectionProfileStore _store;

    /// <summary>Stores whether passwords, tokens and authentication data are written and imported.</summary>
    [Reactive]
    private bool _includeSecrets;

    /// <summary>Stores the result of the latest action.</summary>
    [Reactive]
    private string _message = "Save the connection settings under a name to use them again.";

    /// <summary>Stores the name used by the next save.</summary>
    [Reactive]
    private string _name = string.Empty;

    /// <summary>Stores the selected profile name.</summary>
    private string? _selectedName;

    /// <summary>Initializes a new instance of the <see cref="ConnectionProfilesViewModel"/> class.</summary>
    /// <param name="log">Receives the results.</param>
    /// <param name="store">The profile file.</param>
    /// <param name="getEditors">Finds the current editors.</param>
    internal ConnectionProfilesViewModel(LogViewModel log, ConnectionProfileStore store, Func<ProfileEditors> getEditors)
    {
        _log = log;
        _store = store;
        _getEditors = getEditors;
        Run("Reading the profiles", () =>
        {
            Show(_store.Load(), null);
            return Message;
        });
    }

    /// <summary>Gets the names of the saved profiles in alphabetical order.</summary>
    public ObservableCollection<string> Names { get; } = [];

    /// <summary>Gets or sets the selected profile name. A selected name becomes the name of the next save.</summary>
    public string? SelectedName
    {
        get => _selectedName;
        set
        {
            _ = this.RaiseAndSetIfChanged(ref _selectedName, value);
            Name = value ?? Name;
        }
    }

    /// <summary>Gets or sets the function that asks the user for the file of an export or an import. It receives the suggested name of a new file, or null to open one.</summary>
    internal Func<string?, Task<string?>> PickFile { get; set; } = static _ => Task.FromResult<string?>(null);

    /// <summary>Finds a profile by its name.</summary>
    /// <param name="profiles">The profiles.</param>
    /// <param name="name">The name.</param>
    /// <returns>The index, or -1.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Find(List<ConnectionProfile> profiles, string? name) =>
        profiles.FindIndex(profile => string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Describes the parts of profiles that need attention.</summary>
    /// <param name="profiles">The profiles.</param>
    /// <returns>The text, which starts with a space unless it is empty.</returns>
    private static string DescribeGaps(params ReadOnlySpan<ConnectionProfile> profiles)
    {
        SortedSet<string> secrets = [with(StringComparer.CurrentCulture)];
        SortedSet<string> problems = [with(StringComparer.Ordinal)];
        foreach (var profile in profiles)
        {
            secrets.UnionWith(profile.OmittedSecrets);
            problems.UnionWith(profile.Problems);
        }

        var text = secrets.Count == 0 ? string.Empty : $" Not included: {string.Join(", ", secrets)}.";
        return problems.Count == 0 ? text : $"{text} Unusable values were replaced by defaults: {string.Join(", ", problems)}.";
    }

    /// <summary>Deletes the selected profile.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Delete() => Run("Deleting the profile", () =>
    {
        var profiles = _store.Load();
        var index = Find(profiles, SelectedName);
        if (index < 0)
        {
            return "Select a profile first.";
        }

        var name = profiles[index].Name;
        profiles.RemoveAt(index);
        _store.Save(profiles);
        Show(profiles, null);
        return $"Deleted '{name}'. The settings below did not change.";
    });

    /// <summary>Writes the selected profile to a file.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ExportAsync() => RunAsync("Exporting the profile", async () =>
    {
        var profiles = _store.Load();
        var index = Find(profiles, SelectedName);
        if (index < 0)
        {
            return "Select a saved profile first.";
        }

        var profile = Filter(profiles[index]);
        if (await PickFile($"{profile.Name}.json").ConfigureAwait(true) is not { } file)
        {
            return "Nothing was exported.";
        }

        _store.Export(file, [profile]);
        return $"Exported '{profile.Name}' to {file}.{DescribeGaps(profile)}";
    });

    /// <summary>Removes the secrets of a profile unless the user includes them.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The profile to store.</returns>
    private ConnectionProfile Filter(ConnectionProfile profile) => IncludeSecrets ? profile : profile.WithoutSecrets();

    /// <summary>Adds the profiles of a file. A profile whose name is in use gets a number.</summary>
    /// <returns>A task that completes when the command has finished.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task ImportAsync() => RunAsync("Importing the file", async () =>
    {
        if (await PickFile(null).ConfigureAwait(true) is not { } file)
        {
            return "Nothing was imported.";
        }

        var profiles = _store.Load();
        List<ConnectionProfile> added = [];
        foreach (var imported in ConnectionProfileStore.Import(file))
        {
            var name = imported.Name;
            for (var number = 2; Find(profiles, name) >= 0; number++)
            {
                name = $"{imported.Name} ({number})";
            }

            var profile = Filter(imported.Rename(name));
            added.Add(profile);
            profiles.Add(profile);
        }

        if (added.Count == 0)
        {
            return "The file contains no profiles.";
        }

        _store.Save(profiles);
        Show(profiles, added[0].Name);
        return $"Imported: {string.Join(", ", added.ConvertAll(static profile => profile.Name))}.{DescribeGaps([.. added])}";
    });

    /// <summary>Copies the selected profile into the editors. An open connection does not change.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Load() => Run("Loading the profile", () =>
    {
        var profiles = _store.Load();
        var index = Find(profiles, SelectedName);
        if (index < 0)
        {
            return "Select a profile first.";
        }

        var profile = profiles[index];
        profile.Apply(_getEditors());
        return $"Loaded '{profile.Name}'. Connect to use it.{DescribeGaps(profile)}";
    });

    /// <summary>Runs an action and shows its result or its failure.</summary>
    /// <param name="operation">The action name used in a failure.</param>
    /// <param name="action">The action, which returns the text for the user.</param>
    private void Run(string operation, Func<string> action) => _ = RunAsync(operation, () => Task.FromResult(action()));

    /// <summary>Runs an action and shows its result or its failure.</summary>
    /// <param name="operation">The action name used in a failure.</param>
    /// <param name="action">The action, which returns the text for the user.</param>
    /// <returns>A task that completes when the action has finished or failed.</returns>
    private async Task RunAsync(string operation, Func<Task<string>> action)
    {
        try
        {
            Message = await action().ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            Message = $"{operation} failed: {exception.Message}";
            _log.Add(new(_log.Now, ToolkitLogLevel.Error, LogSource, Message) { Detail = exception.ToString() });
        }
    }

    /// <summary>Saves the values of the editors. A profile with the same name is replaced.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Save() => Run("Saving the profile", () =>
    {
        var name = Name.Trim();
        if (name.Length == 0)
        {
            return "Enter a name for the profile first.";
        }

        var profile = Filter(ConnectionProfile.Capture(name, _getEditors()));
        var profiles = _store.Load();
        var index = Find(profiles, name);
        if (index < 0)
        {
            profiles.Add(profile);
        }
        else
        {
            profiles[index] = profile;
        }

        _store.Save(profiles);
        Show(profiles, name);
        return $"Saved '{name}'.{DescribeGaps(profile)}";
    });

    /// <summary>Lists the profiles.</summary>
    /// <param name="profiles">The profiles.</param>
    /// <param name="selected">The name of the profile to select, or null.</param>
    private void Show(List<ConnectionProfile> profiles, string? selected)
    {
        Names.Clear();
        foreach (var name in new SortedSet<string>(profiles.ConvertAll(static profile => profile.Name), StringComparer.CurrentCultureIgnoreCase))
        {
            Names.Add(name);
        }

        SelectedName = selected;
    }
}
