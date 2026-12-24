// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using MQTTnet.Exceptions;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Reports a subscription that the broker refused.</summary>
[System.Diagnostics.DebuggerDisplay("MqttSubscriptionRejectedException: {Message}")]
public sealed class MqttSubscriptionRejectedException : MqttCommunicationException
{
    /// <summary>Initializes a new instance of the <see cref="MqttSubscriptionRejectedException"/> class.</summary>
    public MqttSubscriptionRejectedException()
        : base("The broker refused the subscription.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttSubscriptionRejectedException"/> class.</summary>
    /// <param name="message">The exception message.</param>
    public MqttSubscriptionRejectedException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttSubscriptionRejectedException"/> class.</summary>
    /// <param name="message">The exception message.</param>
    /// <param name="innerException">The cause of the refusal.</param>
    public MqttSubscriptionRejectedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MqttSubscriptionRejectedException"/> class.</summary>
    /// <param name="subscribeResult">The result that contains at least one refused filter.</param>
    /// <exception cref="ArgumentNullException"><paramref name="subscribeResult"/> is <see langword="null"/>.</exception>
    public MqttSubscriptionRejectedException(MqttClientSubscribeResult subscribeResult)
        : base(CreateMessage(subscribeResult)) => SubscribeResult = subscribeResult;

    /// <summary>Gets the result returned by the broker, when one is available.</summary>
    public MqttClientSubscribeResult? SubscribeResult { get; }

    /// <summary>Describes the refused filters.</summary>
    /// <param name="subscribeResult">The result returned by the broker.</param>
    /// <returns>The exception message.</returns>
    private static string CreateMessage(MqttClientSubscribeResult subscribeResult)
    {
        ArgumentNullException.ThrowIfNull(subscribeResult);
        List<string> refusals = [];
        foreach (var item in subscribeResult.Items)
        {
            if (item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2)
            {
                refusals.Add($"'{item.TopicFilter.Topic}': {item.ResultCode}");
            }
        }

        var message = $"The broker refused the subscription to {string.Join(", ", refusals)}.";
        return string.IsNullOrEmpty(subscribeResult.ReasonString) ? message : $"{message} {subscribeResult.ReasonString}";
    }
}
