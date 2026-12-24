// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;

namespace MQTTnet.Rx.Toolkit.Diagnostics;

/// <summary>Tests the MQTT exchanges of a connection.</summary>
/// <param name="client">The client.</param>
/// <param name="options">The client options.</param>
/// <param name="topic">The test topic, or an empty string to test only CONNECT.</param>
internal sealed class MqttProbe(IMqttClient client, MqttClientOptions options, string topic)
{
    /// <summary>The first reason code of a refused subscription.</summary>
    private const int FirstRefusal = 0x80;

    /// <summary>The number of bytes in a kibibyte.</summary>
    private const int Kibibyte = 1024;

    /// <summary>Stores the payload that identifies the test message.</summary>
    private readonly string _payload = $"MQTTnet.Rx Toolkit connection test {Guid.NewGuid():N}";

    /// <summary>Completes when the test message returns.</summary>
    private readonly TaskCompletionSource _returned = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Stores the quality of service of the test message.</summary>
    private MqttQualityOfServiceLevel _qualityOfService = MqttQualityOfServiceLevel.AtLeastOnce;

    /// <summary>Sends CONNECT and reads the limits announced by the broker.</summary>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The findings.</returns>
    internal async Task<DiagnosticResult> ConnectAsync(CancellationToken cancellationToken)
    {
        var result = await client.ConnectAsync(options, cancellationToken).ConfigureAwait(false);
        if (result.ResultCode != MqttClientConnectResultCode.Success)
        {
            return DiagnosticResult.Failed(
                $"The broker refused the connection: {MqttReasonDescriber.Describe(result.ResultCode, result.ReasonString, result.UserProperties)}.",
                "The network works, but the broker does not accept this client. Check the user name, the password and the access rules. "
                + "A broker that knows its clients by name needs the option 'Use the configured client ID'.");
        }

        var capabilities = MqttServerCapabilities.From(result);
        if (capabilities.MaximumQoS < _qualityOfService)
        {
            _qualityOfService = capabilities.MaximumQoS;
        }

        return DiagnosticResult.Passed(Describe(capabilities));
    }

    /// <summary>Publishes the test message and waits until it returns.</summary>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The findings.</returns>
    internal async Task<DiagnosticResult> PublishAsync(CancellationToken cancellationToken)
    {
        if (topic.Length == 0)
        {
            return SkipWithoutTopic();
        }

        var message = new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(_payload).WithQualityOfServiceLevel(_qualityOfService).Build();
        var result = await client.PublishAsync(message, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return DiagnosticResult.Failed(
                $"The broker refused the message: {MqttReasonDescriber.Describe(result.ReasonCode, result.ReasonString, result.UserProperties)}.",
                "Check whether the access rules allow this user to publish to the test topic.");
        }

        await _returned.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        return DiagnosticResult.Passed($"A message with {_qualityOfService} returned from '{topic}'.");
    }

    /// <summary>Subscribes to the test topic.</summary>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The findings.</returns>
    internal async Task<DiagnosticResult> SubscribeAsync(CancellationToken cancellationToken)
    {
        if (topic.Length == 0)
        {
            return SkipWithoutTopic();
        }

        client.ApplicationMessageReceivedAsync += OnMessageAsync;
        var result = await client.SubscribeAsync(topic, _qualityOfService, cancellationToken).ConfigureAwait(false);
        foreach (var item in result.Items)
        {
            if ((int)item.ResultCode >= FirstRefusal)
            {
                return DiagnosticResult.Failed(
                    $"The broker refused '{topic}': {MqttReasonDescriber.Describe(item.ResultCode, result.ReasonString, result.UserProperties)}.",
                    "Check whether the access rules allow this user to read the test topic.");
            }
        }

        return DiagnosticResult.Passed($"The broker accepted '{topic}'.");
    }

    /// <summary>Lists the announced limits.</summary>
    /// <param name="capabilities">The capabilities.</param>
    /// <returns>The text.</returns>
    private static string Describe(MqttServerCapabilities capabilities)
    {
        if (!capabilities.IsMqtt5)
        {
            return "Accepted. This MQTT version does not announce the limits of the broker.";
        }

        var text = new StringBuilder(string.Create(
            CultureInfo.InvariantCulture,
            $"Accepted with MQTT 5. Limits: {capabilities.MaximumQoS}, {capabilities.ReceiveMaximum} unacknowledged messages, {capabilities.TopicAliasMaximum} topic aliases, packets "));
        _ = capabilities.MaximumPacketSize is { } size
            ? text.Append(CultureInfo.InvariantCulture, $"up to {size / Kibibyte} KiB.")
            : text.Append("of any size.");
        List<string> missing = [];
        AddMissing(missing, capabilities.RetainAvailable, "retained messages");
        AddMissing(missing, capabilities.WildcardSubscriptionAvailable, "wildcard subscriptions");
        AddMissing(missing, capabilities.SharedSubscriptionAvailable, "shared subscriptions");
        return missing.Count == 0 ? text.ToString() : text.Append(" Not available: ").AppendJoin(", ", missing).Append('.').ToString();
    }

    /// <summary>Adds a feature that the broker does not support.</summary>
    /// <param name="missing">The list to extend.</param>
    /// <param name="isAvailable">Whether the broker supports the feature.</param>
    /// <param name="name">The feature.</param>
    private static void AddMissing(List<string> missing, bool isAvailable, string name)
    {
        if (!isAvailable)
        {
            missing.Add(name);
        }
    }

    /// <summary>Creates the result of a step that needs a test topic.</summary>
    /// <returns>The result.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DiagnosticResult SkipWithoutTopic() => DiagnosticResult.Skipped("Enter a test topic to test messages.");

    /// <summary>Recognizes the test message.</summary>
    /// <param name="args">The received message.</param>
    /// <returns>A completed task.</returns>
    private Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        if (args.ApplicationMessage.ConvertPayloadToString() == _payload)
        {
            _ = _returned.TrySetResult();
        }

        return Task.CompletedTask;
    }
}
