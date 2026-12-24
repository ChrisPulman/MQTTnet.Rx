// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Toolkit.Profiles;
using MQTTnet.Rx.Toolkit.ViewModels;

namespace MQTTnet.Rx.Toolkit.Tests.Profiles;

/// <summary>Verifies the content of saved connection profiles.</summary>
public sealed class ConnectionProfileTests
{
    /// <summary>The profile name used by the tests.</summary>
    private const string Name = "Plant";

    /// <summary>The name shown when the MQTT password is left out.</summary>
    private const string PasswordLabel = "MQTT password";

    /// <summary>The start of every text that must not be stored without consent.</summary>
    private const string Secret = "secret-";

    /// <summary>The editor fields that belong to the next authentication step and not to the connection.</summary>
    private static readonly HashSet<string> DraftProperties =
    [
        nameof(ConnectionOptionsViewModel.EnhancedAuthenticationStepData),
        nameof(ConnectionOptionsViewModel.EnhancedAuthenticationStepDataFormat),
        nameof(ConnectionOptionsViewModel.EnhancedAuthenticationStepReason),
        nameof(ConnectionOptionsViewModel.EnhancedAuthenticationStepReasonCode),
    ];

    /// <summary>Checks that a profile restores every setting of both editors.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task ProfileKeepsEverySettingAsync()
    {
        using var connection = new ConnectionOptionsViewModel();
        var editors = new ProfileEditors(connection, new());
        ChangeAll(connection);
        ChangeAll(editors.Subscription);
        AddRows(editors);
        var json = JsonNode.Parse(ConnectionProfile.Capture(Name, editors).ToJson().ToJsonString());
        var profile = ConnectionProfile.Parse(json);
        using var restoredConnection = new ConnectionOptionsViewModel();
        var restored = new ProfileEditors(restoredConnection, new());
        profile.Apply(restored);
        await Assert.That(profile.Name).IsEqualTo(Name);
        await Assert.That(profile.Problems).IsEmpty();
        await Assert.That(profile.OmittedSecrets).IsEmpty();
        foreach (var (expected, actual) in new (object, object)[] { (connection, restoredConnection), (editors.Subscription, restored.Subscription) })
        {
            foreach (var property in GetSettings(expected))
            {
                await Assert.That(property.GetValue(actual)).IsEqualTo(property.GetValue(expected)).Because(property.Name);
            }
        }

        await Assert.That(ProfileLists.ReadProperties(restoredConnection.UserProperties).ToJsonString()).IsEqualTo("""[{"name":"token","value":"secret-a"},{"name":"site","value":"north"}]""");
        await Assert.That(ProfileLists.ReadProperties(restoredConnection.WillUserProperties).ToJsonString()).IsEqualTo("""[{"name":"will","value":"1"}]""");
        await Assert.That(ProfileLists.ReadProperties(restored.Subscription.UserProperties).ToJsonString()).IsEqualTo("""[{"name":"api-key","value":"secret-b"}]""");
        await Assert.That(ProfileLists.ReadSteps(restoredConnection.EnhancedAuthenticationSteps).ToJsonString())
            .IsEqualTo("""[{"data":"secret-c","dataFormat":"Base64","reason":"because","reasonCode":"ReAuthenticate"}]""");
    }

    /// <summary>Checks that applying a profile without members restores the defaults, so that nothing of the previous broker remains.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MissingMembersRestoreDefaultsAsync()
    {
        using var connection = new ConnectionOptionsViewModel();
        var editors = new ProfileEditors(connection, new());
        ChangeAll(connection);
        ChangeAll(editors.Subscription);
        AddRows(editors);
        ConnectionProfile.Parse(new JsonObject { ["name"] = $" {Name} ", ["host"] = "broker.example" }).Apply(editors);
        using var defaults = new ConnectionOptionsViewModel();
        await Assert.That(connection.Host).IsEqualTo("broker.example");
        connection.Host = defaults.Host;
        foreach (var property in GetSettings(connection))
        {
            await Assert.That(property.GetValue(connection)).IsEqualTo(property.GetValue(defaults)).Because(property.Name);
        }

        await Assert.That(connection.UserProperties).IsEmpty();
        await Assert.That(connection.EnhancedAuthenticationSteps).IsEmpty();
        await Assert.That(editors.Subscription.TopicFilter).IsEqualTo("#");
    }

    /// <summary>Checks that secrets are left out and named.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SecretsAreLeftOutAndNamedAsync()
    {
        using var connection = new ConnectionOptionsViewModel
        {
            Username = "operator",
            Password = $"{Secret}1",
            ConnectionUri = $"mqtts://operator:{Secret}2@broker.example:8883",
            WebSocketUri = $"wss://broker.example/mqtt?token={Secret}3",
            WebSocketProxyAddress = $"http://{Secret}4@proxy.example",
            WebSocketProxyPassword = $"{Secret}5",
            WebSocketCredentialPassword = $"{Secret}6",
            WebSocketHeaders = $"Authorization: Bearer {Secret}7",
            WebSocketCookies = $"session={Secret}8",
            ClientCertificatePassword = $"{Secret}9",
            EnhancedAuthenticationData = $"{Secret}10",
        };
        var editors = new ProfileEditors(connection, new());
        AddRows(editors);
        var profile = ConnectionProfile.Capture(Name, editors);
        await Assert.That(profile.ToJson().ToJsonString()).Contains(Secret);
        var filtered = profile.WithoutSecrets();
        var text = filtered.ToJson().ToJsonString();
        await Assert.That(text).DoesNotContain(Secret);
        await Assert.That(text).Contains("\"username\":\"operator\"");
        await Assert.That(text).Contains("mqtts://broker.example:8883");
        await Assert.That(text).Contains("wss://broker.example/mqtt\"");
        await Assert.That(text).Contains("{\"name\":\"site\",\"value\":\"north\"}");
        string[] labels =
        [
            "credentials in the connection URI",
            "credentials in the WebSocket URI",
            PasswordLabel,
            "values of connection user properties",
            "authentication data",
            "data of the authentication steps",
            "WebSocket password",
            "WebSocket headers",
            "WebSocket cookies",
            "credentials in the proxy address",
            "proxy password",
            "client certificate password",
            "values of subscription user properties",
        ];
        await Assert.That(filtered.OmittedSecrets).IsEquivalentTo(labels);
        var parsed = ConnectionProfile.Parse(filtered.ToJson());
        await Assert.That(parsed.OmittedSecrets).IsEquivalentTo(labels);
        await Assert.That(parsed.WithoutSecrets().OmittedSecrets).Count().IsEqualTo(labels.Length);
        connection.Password = $"{Secret}11";
        var refilled = new JsonObject { ["name"] = Name, ["password"] = $"{Secret}12", ["omittedSecrets"] = new JsonArray(PasswordLabel, 1) };
        await Assert.That(ConnectionProfile.Parse(refilled).WithoutSecrets().OmittedSecrets).IsEquivalentTo([PasswordLabel]);
    }

    /// <summary>Checks which parts of an address are removed.</summary>
    /// <param name="address">The address.</param>
    /// <param name="expected">The address without secrets.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("", "")]
    [Arguments("/", "/")]
    [Arguments("broker:1883", "broker:1883")]
    [Arguments("user:pass@broker/a@b", "broker/a@b")]
    [Arguments("ws://broker/a@b#fragment", "ws://broker/a@b")]
    [Arguments("mqtt://a@b:c@broker", "mqtt://broker")]
    public async Task AddressLosesCredentialsAsync(string address, string expected) =>
        await Assert.That(ProfileSecrets.RemoveFromAddress(address)).IsEqualTo(expected);

    /// <summary>Checks that the client identifier of this computer does not reach another one, where it would disconnect this client.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DefaultClientIdentifierIsNotStoredAsync()
    {
        const string member = "clientId";
        using var connection = new ConnectionOptionsViewModel();
        var editors = new ProfileEditors(connection, new());
        await Assert.That(ConnectionProfile.Capture(Name, editors).ToJson().ContainsKey(member)).IsFalse();
        connection.ClientId = "line-1";
        await Assert.That(ConnectionProfile.Capture(Name, editors).ToJson()[member]!.GetValue<string>()).IsEqualTo("line-1");
    }

    /// <summary>Checks that unusable members keep their defaults and unknown members survive a save.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task UnusableMembersAreReportedAsync()
    {
        const int port = 2883;
        const int tooLarge = 70_000;
        var profile = ConnectionProfile.Parse(new JsonObject
        {
            ["name"] = Name,
            ["host"] = 1,
            [nameof(port)] = port,
            ["cleanStart"] = false,
            ["useTls"] = "yes",
            ["receiveMaximum"] = tooLarge,
            ["keepAliveSeconds"] = "30",
            ["transportMode"] = "Carrier pigeon",
            ["protocolVersion"] = "Unknown",
            ["revocationMode"] = new JsonArray(),
            ["userProperties"] = "none",
            ["willUserProperties"] = new JsonArray(1),
            ["subscriptionUserProperties"] = new JsonArray(new JsonObject { ["name"] = "a" }),
            ["enhancedAuthenticationSteps"] = new JsonArray(new JsonObject { ["data"] = "a", ["reason"] = "b", ["dataFormat"] = "Hex", ["reasonCode"] = "?" }),
            ["future"] = "kept",
            ["empty"] = null,
        });
        string[] problems =
        [
            "host",
            "transportMode",
            "protocolVersion",
            "keepAliveSeconds",
            "userProperties",
            "receiveMaximum",
            "enhancedAuthenticationSteps",
            "useTls",
            "revocationMode",
            "willUserProperties",
            "subscriptionUserProperties",
        ];
        await Assert.That(profile.Problems).IsEquivalentTo(problems);
        using var connection = new ConnectionOptionsViewModel { Host = "previous" };
        profile.Rename("Copy").Apply(new(connection, new()));
        await Assert.That(connection.Host).IsEqualTo("localhost");
        await Assert.That(connection.Port).IsEqualTo(port);
        await Assert.That(connection.CleanStart).IsFalse();
        await Assert.That(profile.Rename("Copy").ToJson()["future"]!.GetValue<string>()).IsEqualTo("kept");
        await Assert.That(profile.ToJson().ContainsKey("empty")).IsTrue();
    }

    /// <summary>Checks which list items are refused.</summary>
    /// <param name="json">The list.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("""[{"value":"a"}]""")]
    [Arguments("""[{"data":1,"reason":"b","dataFormat":"Hex","reasonCode":"Success"}]""")]
    [Arguments("""[{"data":"a","dataFormat":"Hex","reasonCode":"Success"}]""")]
    [Arguments("""[{"data":"a","reason":"b","dataFormat":"?","reasonCode":"Success"}]""")]
    public async Task IncompleteItemsAreRefusedAsync(string json)
    {
        using var connection = new ConnectionOptionsViewModel();
        var list = JsonNode.Parse(json)!;
        await Assert.That(ProfileLists.TryWriteProperties(list, connection.UserProperties)).IsFalse();
        await Assert.That(ProfileLists.TryWriteSteps(list, connection.EnhancedAuthenticationSteps)).IsFalse();
    }

    /// <summary>Checks that a profile needs a name.</summary>
    /// <param name="json">The profile.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    [Arguments("[]")]
    [Arguments("{}")]
    [Arguments("""{"name":1}""")]
    [Arguments("""{"name":" "}""")]
    public async Task ProfileNeedsNameAsync(string json) =>
        await Assert.That(() => ConnectionProfile.Parse(JsonNode.Parse(json))).Throws<JsonException>();

    /// <summary>Checks that every setting has its own member.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task MemberNamesAreUniqueAsync()
    {
        HashSet<string> names = ["name", "omittedSecrets"];
        foreach (var setting in ProfileSettings.All)
        {
            await Assert.That(names.Add(setting.Name)).IsTrue().Because(setting.Name);
        }
    }

    /// <summary>Adds rows to every list of the editors.</summary>
    /// <param name="editors">The editors.</param>
    private static void AddRows(ProfileEditors editors)
    {
        editors.Connection.UserProperties.Add(new() { Name = "token", Value = $"{Secret}a" });
        editors.Connection.UserProperties.Add(new() { Name = "site", Value = "north" });
        editors.Connection.UserProperties.Add(new() { Value = "without name" });
        editors.Connection.WillUserProperties.Add(new() { Name = "will", Value = "1" });
        editors.Subscription.UserProperties.Add(new() { Name = "api-key", Value = $"{Secret}b" });
        const PayloadFormat format = PayloadFormat.Base64;
        const MqttAuthenticateReasonCode code = MqttAuthenticateReasonCode.ReAuthenticate;
        editors.Connection.EnhancedAuthenticationSteps.Add(new() { Data = $"{Secret}c", DataFormat = format, Reason = "because", ReasonCode = code });
    }

    /// <summary>Gives every setting a value that differs from its default.</summary>
    /// <param name="editor">The editor.</param>
    private static void ChangeAll(object editor)
    {
        const int number = 11;
        foreach (var property in GetSettings(editor))
        {
            var value = property.GetValue(editor);
            property.SetValue(editor, value switch
            {
                string => $"changed {property.Name}",
                bool flag => !flag,
                Enum choice => FindOther(editor, choice),
                _ => Convert.ChangeType(number, property.PropertyType, null),
            });
        }
    }

    /// <summary>Finds another value in the list from which the user selects.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="current">The current value.</param>
    /// <returns>The other value, or the current one when there is no choice.</returns>
    private static object FindOther(object editor, Enum current)
    {
        foreach (var property in editor.GetType().GetProperties())
        {
            if (property.PropertyType != typeof(IReadOnlyList<>).MakeGenericType(current.GetType()))
            {
                continue;
            }

            foreach (var choice in (IEnumerable)property.GetValue(editor)!)
            {
                if (!current.Equals(choice))
                {
                    return choice;
                }
            }
        }

        return current;
    }

    /// <summary>Gets the settings of an editor.</summary>
    /// <param name="editor">The editor.</param>
    /// <returns>The public properties that can be changed.</returns>
    private static List<PropertyInfo> GetSettings(object editor)
    {
        List<PropertyInfo> settings = [];
        foreach (var property in editor.GetType().GetProperties())
        {
            if (property.CanWrite && !DraftProperties.Contains(property.Name))
            {
                settings.Add(property);
            }
        }

        return settings;
    }
}
