// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using MQTTnet.Formatter;
using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.ViewModels;

/// <summary>Maps the MQTT settings, and leaves out the settings that the selected protocol version cannot send.</summary>
internal sealed partial class ConnectionOptionsViewModel
{
    /// <summary>Gets a value indicating whether the selected protocol version is MQTT 5.</summary>
    private bool SupportsMqtt5 => ProtocolVersion == MqttProtocolVersion.V500;

    /// <summary>Lists the entered settings that have no effect on the selected protocol version or transport.</summary>
    /// <returns>The displayed names of the settings.</returns>
    internal IReadOnlyList<string> GetIgnoredOptions()
    {
        List<string> ignored = [];
        if (!SupportsMqtt5)
        {
            AddIgnoredConnectionOptions(ignored);
            AddIgnoredWillOptions(ignored);
        }

        if (UseTls && UsesWebSocket)
        {
            AddWhen(ignored, SslProtocols != System.Security.Authentication.SslProtocols.None, "TLS versions");
            AddWhen(ignored, !string.Equals(TlsApplicationProtocols, DefaultApplicationProtocol, StringComparison.Ordinal), "TLS application protocols");
            AddWhen(ignored, TlsTargetHost.Length != 0, "TLS target host");
        }

        return ignored;
    }

    /// <summary>Adds a name when its setting has been entered.</summary>
    /// <param name="names">The names.</param>
    /// <param name="isEntered">Whether the setting has been entered.</param>
    /// <param name="name">The displayed name.</param>
    private static void AddWhen(List<string> names, bool isEntered, string name)
    {
        if (isEntered)
        {
            names.Add(name);
        }
    }

    /// <summary>Determines whether a list contains a complete user property.</summary>
    /// <param name="properties">The editable rows.</param>
    /// <returns><see langword="true"/> when at least one row can be sent.</returns>
    private static bool HasProperty(IReadOnlyList<UserPropertyViewModel> properties)
    {
        foreach (var property in properties)
        {
            if (property.IsValid)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lists the entered connection settings that need MQTT 5.</summary>
    /// <param name="ignored">Receives the names.</param>
    private void AddIgnoredConnectionOptions(List<string> ignored)
    {
        AddWhen(ignored, SessionExpirySeconds != 0, "session expiry");
        AddWhen(ignored, ReceiveMaximum != DefaultReceiveMaximum, "receive maximum");
        AddWhen(ignored, TopicAliasMaximum != DefaultTopicAliasMaximum, "topic alias maximum");
        AddWhen(ignored, MaximumPacketSize != DefaultMaximumPacketSize, "maximum packet size");
        AddWhen(ignored, RequestResponseInformation, "response information");
        AddWhen(ignored, HasProperty(UserProperties), "user properties");
        AddWhen(ignored, EnhancedAuthenticationMethod.Length != 0 || EnhancedAuthenticationSteps.Count != 0, "enhanced authentication");
    }

    /// <summary>Lists the entered will settings that need MQTT 5.</summary>
    /// <param name="ignored">Receives the names.</param>
    private void AddIgnoredWillOptions(List<string> ignored)
    {
        if (WillTopic.Length == 0)
        {
            return;
        }

        AddWhen(ignored, WillDelaySeconds != 0, "will delay");
        AddWhen(ignored, WillMessageExpirySeconds != 0, "will message expiry");
        AddWhen(ignored, WillResponseTopic.Length != 0, "will response topic");
        AddWhen(ignored, WillCorrelationData.Length != 0, "will correlation data");
        AddWhen(ignored, HasProperty(WillUserProperties), "will user properties");
    }

    /// <summary>Configures the user name and password.</summary>
    /// <param name="builder">The client options builder.</param>
    private void ConfigureCredentials(MqttClientOptionsBuilder builder)
    {
        if (UseCredentials || Username.Length != 0 || Password.Length != 0)
        {
            _ = builder.WithCredentials(Username, MqttPayloadEncoding.BuildBytes(Password, PasswordFormat));
        }
    }

    /// <summary>Configures the enhanced-authentication method, its initial data and the handler of broker challenges.</summary>
    /// <param name="builder">The client options builder.</param>
    /// <exception cref="InvalidOperationException">Response steps are configured without a method.</exception>
    private void ConfigureEnhancedAuthentication(MqttClientOptionsBuilder builder)
    {
        var hasMethod = !string.IsNullOrWhiteSpace(EnhancedAuthenticationMethod);
        if (hasMethod)
        {
            _ = builder.WithEnhancedAuthentication(
                EnhancedAuthenticationMethod,
                MqttPayloadEncoding.BuildBytes(EnhancedAuthenticationData, EnhancedAuthenticationDataFormat));
        }

        if (EnhancedAuthenticationHandler is not null)
        {
            _ = builder.WithEnhancedAuthenticationHandler(EnhancedAuthenticationHandler);
            return;
        }

        if (hasMethod)
        {
            // MQTTnet calls the handler for every challenge, so a method without steps needs a handler too.
            _ = builder.WithEnhancedAuthenticationHandler(new ScriptedEnhancedAuthenticationHandler([.. EnhancedAuthenticationSteps]));
            return;
        }

        if (EnhancedAuthenticationSteps.Count != 0)
        {
            throw new InvalidOperationException("Enhanced-authentication steps require an authentication method, because a broker cannot send a challenge without it.");
        }
    }

    /// <summary>Configures the connection settings that only MQTT 5 can send.</summary>
    /// <param name="builder">The client options builder.</param>
    private void ConfigureMqtt5(MqttClientOptionsBuilder builder)
    {
        _ = builder
            .WithSessionExpiryInterval(SessionExpirySeconds)
            .WithReceiveMaximum(ReceiveMaximum)
            .WithTopicAliasMaximum(TopicAliasMaximum)
            .WithMaximumPacketSize(MaximumPacketSize)
            .WithRequestProblemInformation(RequestProblemInformation)
            .WithRequestResponseInformation(RequestResponseInformation);
        foreach (var property in UserProperties)
        {
            if (property.IsValid)
            {
                _ = builder.WithUserProperty(property.Name, Encoding.UTF8.GetBytes(property.Value).AsMemory());
            }
        }
    }

    /// <summary>Configures the will message.</summary>
    /// <param name="builder">The client options builder.</param>
    private void ConfigureWill(MqttClientOptionsBuilder builder)
    {
        if (WillTopic.Length == 0)
        {
            return;
        }

        _ = builder
            .WithWillTopic(WillTopic)
            .WithWillPayload(MqttPayloadEncoding.BuildBytes(WillPayload, WillPayloadFormat))
            .WithWillRetain(WillRetain)
            .WithWillQualityOfServiceLevel(WillQualityOfService);
        if (SupportsMqtt5)
        {
            ConfigureMqtt5Will(builder);
        }
    }

    /// <summary>Configures the will settings that only MQTT 5 can send.</summary>
    /// <param name="builder">The client options builder.</param>
    private void ConfigureMqtt5Will(MqttClientOptionsBuilder builder)
    {
        _ = builder
            .WithWillDelayInterval(WillDelaySeconds)
            .WithWillPayloadFormatIndicator(WillPayloadFormatIndicator)
            .WithWillMessageExpiryInterval(WillMessageExpirySeconds);
        if (!string.IsNullOrWhiteSpace(WillContentType))
        {
            _ = builder.WithWillContentType(WillContentType);
        }

        if (!string.IsNullOrWhiteSpace(WillResponseTopic))
        {
            _ = builder.WithWillResponseTopic(WillResponseTopic);
        }

        if (!string.IsNullOrWhiteSpace(WillCorrelationData))
        {
            _ = builder.WithWillCorrelationData(MqttPayloadEncoding.BuildBytes(WillCorrelationData, WillCorrelationDataFormat));
        }

        foreach (var property in WillUserProperties)
        {
            if (property.IsValid)
            {
                _ = builder.WithWillUserProperty(property.Name, Encoding.UTF8.GetBytes(property.Value).AsMemory());
            }
        }
    }
}
