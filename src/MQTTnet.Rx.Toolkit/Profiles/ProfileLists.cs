// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Profiles;

/// <summary>Converts the editable lists of a profile.</summary>
internal static class ProfileLists
{
    /// <summary>The member that contains the data of an authentication step.</summary>
    internal const string DataMember = "data";

    /// <summary>The member that contains the name of a user property.</summary>
    internal const string NameMember = "name";

    /// <summary>The member that contains the value of a user property.</summary>
    internal const string ValueMember = "value";

    /// <summary>The member that contains the encoding of the data of an authentication step.</summary>
    private const string FormatMember = "dataFormat";

    /// <summary>The member that contains the reason text of an authentication step.</summary>
    private const string ReasonMember = "reason";

    /// <summary>The member that contains the reason code of an authentication step.</summary>
    private const string ReasonCodeMember = "reasonCode";

    /// <summary>Reads the user properties that have a name.</summary>
    /// <param name="properties">The edited rows.</param>
    /// <returns>The JSON list.</returns>
    internal static JsonNode ReadProperties(ObservableCollection<UserPropertyViewModel> properties)
    {
        var list = new JsonArray();
        foreach (var property in properties)
        {
            if (property.IsValid)
            {
                list.Add((JsonNode)new JsonObject { [NameMember] = property.Name, [ValueMember] = property.Value });
            }
        }

        return list;
    }

    /// <summary>Reads the scripted authentication steps.</summary>
    /// <param name="steps">The edited steps.</param>
    /// <returns>The JSON list.</returns>
    internal static JsonNode ReadSteps(ObservableCollection<EnhancedAuthenticationStepViewModel> steps)
    {
        var list = new JsonArray();
        foreach (var step in steps)
        {
            var format = step.DataFormat.ToString();
            var reasonCode = step.ReasonCode.ToString();
            list.Add((JsonNode)new JsonObject { [DataMember] = step.Data, [FormatMember] = format, [ReasonMember] = step.Reason, [ReasonCodeMember] = reasonCode });
        }

        return list;
    }

    /// <summary>Reads a text.</summary>
    /// <param name="node">The JSON node.</param>
    /// <returns>The text, or null when the node is missing or is not text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string? ReadText(JsonNode? node) => node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    /// <summary>Replaces the user properties of an editor.</summary>
    /// <param name="node">The JSON list.</param>
    /// <param name="properties">The edited rows.</param>
    /// <returns><see langword="true"/> when every item could be used.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryWriteProperties(JsonNode node, ObservableCollection<UserPropertyViewModel> properties) =>
        TryReplace(node, properties, CreateProperty);

    /// <summary>Replaces the authentication steps of an editor.</summary>
    /// <param name="node">The JSON list.</param>
    /// <param name="steps">The edited steps.</param>
    /// <returns><see langword="true"/> when every item could be used.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryWriteSteps(JsonNode node, ObservableCollection<EnhancedAuthenticationStepViewModel> steps) =>
        TryReplace(node, steps, CreateStep);

    /// <summary>Creates a user property.</summary>
    /// <param name="item">The JSON object.</param>
    /// <returns>The row, or null when a member is missing.</returns>
    private static UserPropertyViewModel? CreateProperty(JsonObject item) =>
        ReadText(item[NameMember]) is { } name && ReadText(item[ValueMember]) is { } value ? new() { Name = name, Value = value } : null;

    /// <summary>Creates an authentication step.</summary>
    /// <param name="item">The JSON object.</param>
    /// <returns>The step, or null when a member is missing or unknown.</returns>
    private static EnhancedAuthenticationStepViewModel? CreateStep(JsonObject item) =>
        ReadText(item[DataMember]) is { } data
        && ReadText(item[ReasonMember]) is { } reason
        && Enum.TryParse<PayloadFormat>(ReadText(item[FormatMember]), true, out var format)
        && Enum.TryParse<MqttAuthenticateReasonCode>(ReadText(item[ReasonCodeMember]), true, out var reasonCode)
            ? new() { Data = data, DataFormat = format, Reason = reason, ReasonCode = reasonCode }
            : null;

    /// <summary>Replaces a list when every item can be converted.</summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="node">The JSON list.</param>
    /// <param name="target">The edited rows.</param>
    /// <param name="convert">Converts one item, or returns null when it is unusable.</param>
    /// <returns><see langword="true"/> when the list was replaced.</returns>
    private static bool TryReplace<T>(JsonNode node, ObservableCollection<T> target, Func<JsonObject, T?> convert)
        where T : class
    {
        if (node is not JsonArray list)
        {
            return false;
        }

        List<T> rows = [];
        foreach (var item in list)
        {
            if (item is not JsonObject content || convert(content) is not { } row)
            {
                return false;
            }

            rows.Add(row);
        }

        target.Clear();
        foreach (var row in rows)
        {
            target.Add(row);
        }

        return true;
    }
}
