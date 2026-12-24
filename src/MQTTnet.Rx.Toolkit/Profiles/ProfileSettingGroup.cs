// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Profiles;

/// <summary>Adds the settings of one editor to the list of profile settings.</summary>
/// <typeparam name="TEditor">The editor type.</typeparam>
/// <param name="select">Finds the editor.</param>
/// <param name="settings">Receives the settings.</param>
internal sealed class ProfileSettingGroup<TEditor>(Func<ProfileEditors, TEditor> select, List<ProfileSetting> settings)
{
    /// <summary>Reads a value of one type from a JSON node.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="node">The JSON node.</param>
    /// <param name="editor">The editor that receives the value.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the editor can use the value.</returns>
    private delegate bool Reader<T>(JsonNode node, TEditor editor, out T value);

    /// <summary>Adds the address of a server, which can contain credentials and access tokens.</summary>
    /// <param name="name">The member name.</param>
    /// <param name="label">The name shown when the credentials are left out.</param>
    /// <param name="get">Reads the value.</param>
    /// <param name="set">Writes the value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Address(string name, string label, Func<TEditor, string> get, Action<TEditor, string> set) =>
        settings.Add(CreateText(name, get, set) with
        {
            SecretLabel = label,
            RemoveSecrets = static node => JsonValue.Create(ProfileSecrets.RemoveFromAddress(node.GetValue<string>())),
        });

    /// <summary>Adds a value that is selected from a list.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="name">The member name.</param>
    /// <param name="choices">Lists the values offered by the editor.</param>
    /// <param name="get">Reads the value.</param>
    /// <param name="set">Writes the value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Choice<T>(string name, Func<TEditor, IReadOnlyList<T>> choices, Func<TEditor, T> get, Action<TEditor, T> set)
        where T : struct, Enum => settings.Add(Create(
            name,
            editor => JsonValue.Create(get(editor).ToString()),
            set,
            (JsonNode node, TEditor editor, out T value) => Enum.TryParse(ProfileLists.ReadText(node), true, out value) && Contains(choices(editor), value)));

    /// <summary>Adds a value that is on or off.</summary>
    /// <param name="name">The member name.</param>
    /// <param name="get">Reads the value.</param>
    /// <param name="set">Writes the value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Flag(string name, Func<TEditor, bool> get, Action<TEditor, bool> set) => settings.Add(Create(
        name,
        editor => JsonValue.Create(get(editor)),
        set,
        static (JsonNode node, TEditor _, out bool value) =>
        {
            value = node.GetValueKind() == System.Text.Json.JsonValueKind.True;
            return value || node.GetValueKind() == System.Text.Json.JsonValueKind.False;
        }));

    /// <summary>Adds text whose default belongs to this computer.</summary>
    /// <param name="name">The member name.</param>
    /// <param name="get">Reads the value.</param>
    /// <param name="set">Writes the value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void LocalText(string name, Func<TEditor, string> get, Action<TEditor, string> set) =>
        settings.Add(CreateText(name, get, set) with { HasLocalDefault = true });

    /// <summary>Adds a whole number.</summary>
    /// <typeparam name="T">The number type.</typeparam>
    /// <param name="name">The member name.</param>
    /// <param name="get">Reads the value.</param>
    /// <param name="set">Writes the value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Number<T>(string name, Func<TEditor, T> get, Action<TEditor, T> set)
        where T : struct, IBinaryInteger<T> => settings.Add(Create(
            name,
            editor => JsonValue.Create(long.CreateChecked(get(editor))),
            set,
            static (JsonNode node, TEditor _, out T value) =>
                T.TryParse(node.ToJsonString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value)));

    /// <summary>Adds a list of MQTT 5 user properties. Values whose names suggest a password or a token are secrets.</summary>
    /// <param name="name">The member name.</param>
    /// <param name="label">The name shown when a value is left out.</param>
    /// <param name="get">Finds the list.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Properties(string name, string label, Func<TEditor, ObservableCollection<UserPropertyViewModel>> get) =>
        settings.Add(new(
            name,
            editors => ProfileLists.ReadProperties(get(select(editors))),
            (editors, node) => ProfileLists.TryWriteProperties(node, get(select(editors))))
        { SecretLabel = label, RemoveSecrets = ProfileSecrets.RemoveFromProperties });

    /// <summary>Adds text that is a secret as a whole.</summary>
    /// <param name="name">The member name.</param>
    /// <param name="label">The name shown when the text is left out.</param>
    /// <param name="get">Reads the value.</param>
    /// <param name="set">Writes the value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Secret(string name, string label, Func<TEditor, string> get, Action<TEditor, string> set) =>
        settings.Add(CreateText(name, get, set) with
        {
            SecretLabel = label,
            RemoveSecrets = static _ => JsonValue.Create(string.Empty),
        });

    /// <summary>Adds the scripted authentication steps, whose data is a secret.</summary>
    /// <param name="name">The member name.</param>
    /// <param name="label">The name shown when data is left out.</param>
    /// <param name="get">Finds the list.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Steps(string name, string label, Func<TEditor, ObservableCollection<EnhancedAuthenticationStepViewModel>> get) =>
        settings.Add(new(
            name,
            editors => ProfileLists.ReadSteps(get(select(editors))),
            (editors, node) => ProfileLists.TryWriteSteps(node, get(select(editors))))
        { SecretLabel = label, RemoveSecrets = ProfileSecrets.RemoveFromSteps });

    /// <summary>Adds text.</summary>
    /// <param name="name">The member name.</param>
    /// <param name="get">Reads the value.</param>
    /// <param name="set">Writes the value.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Text(string name, Func<TEditor, string> get, Action<TEditor, string> set) => settings.Add(CreateText(name, get, set));

    /// <summary>Determines whether the editor offers a value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="choices">The offered values.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the value is offered.</returns>
    private static bool Contains<T>(IReadOnlyList<T> choices, T value)
        where T : struct, Enum
    {
        foreach (var choice in choices)
        {
            if (EqualityComparer<T>.Default.Equals(choice, value))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Creates a setting.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="name">The member name.</param>
    /// <param name="read">Reads the value as JSON.</param>
    /// <param name="set">Writes the value.</param>
    /// <param name="tryRead">Reads the value from JSON.</param>
    /// <returns>The setting.</returns>
    private ProfileSetting Create<T>(string name, Func<TEditor, JsonNode> read, Action<TEditor, T> set, Reader<T> tryRead) => new(
        name,
        editors => read(select(editors)),
        (editors, node) =>
        {
            var editor = select(editors);
            if (!tryRead(node, editor, out var value))
            {
                return false;
            }

            set(editor, value);
            return true;
        });

    /// <summary>Creates a text setting.</summary>
    /// <param name="name">The member name.</param>
    /// <param name="get">Reads the value.</param>
    /// <param name="set">Writes the value.</param>
    /// <returns>The setting.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ProfileSetting CreateText(string name, Func<TEditor, string> get, Action<TEditor, string> set) => Create(
        name,
        editor => JsonValue.Create(get(editor)),
        set,
        static (JsonNode node, TEditor _, out string value) =>
        {
            var text = ProfileLists.ReadText(node);
            value = text ?? string.Empty;
            return text is not null;
        });
}
