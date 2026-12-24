// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using MQTTnet.Server;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Server.Reactive;
#else
namespace MQTTnet.Rx.Server;
#endif

/// <summary>Rejects client requests in the intercepting and validating events of a broker.</summary>
public static class MqttRejectionExtensions
{
    /// <summary>The lowest MQTT 5 reason code that reports a failure.</summary>
    private const int FirstFailureCode = 0x80;

    /// <summary>Provides short answers for published messages.</summary>
    /// <param name="eventArgs">The event data.</param>
    extension(InterceptingPublishEventArgs eventArgs)
    {
        /// <summary>Rejects the message, so that no subscriber receives it.</summary>
        /// <param name="reasonCode">The reason that an MQTT 5 client receives.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reject(MqttPubAckReasonCode reasonCode) => eventArgs.Reject(reasonCode, null, false);

        /// <summary>Rejects the message, so that no subscriber receives it.</summary>
        /// <param name="reasonCode">The reason that an MQTT 5 client receives.</param>
        /// <param name="reasonString">The explanation that an MQTT 5 client receives, if any.</param>
        /// <param name="closeConnection">Whether to close the connection of the client.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
        public void Reject(MqttPubAckReasonCode reasonCode, string? reasonString, bool closeConnection)
        {
            ThrowIfSuccess((int)reasonCode);
            eventArgs.ProcessPublish = false;
            eventArgs.CloseConnection = closeConnection;
            eventArgs.Response.ReasonCode = reasonCode;
            eventArgs.Response.ReasonString = reasonString;
        }
    }

    /// <summary>Provides short answers for subscriptions.</summary>
    /// <param name="eventArgs">The event data.</param>
    extension(InterceptingSubscriptionEventArgs eventArgs)
    {
        /// <summary>Rejects the subscription.</summary>
        /// <param name="reasonCode">The reason that an MQTT 5 client receives.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reject(MqttSubscribeReasonCode reasonCode) => eventArgs.Reject(reasonCode, null, false);

        /// <summary>Rejects the subscription.</summary>
        /// <param name="reasonCode">The reason that an MQTT 5 client receives.</param>
        /// <param name="reasonString">The explanation that an MQTT 5 client receives, if any.</param>
        /// <param name="closeConnection">Whether to close the connection of the client.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
        public void Reject(MqttSubscribeReasonCode reasonCode, string? reasonString, bool closeConnection)
        {
            ThrowIfSuccess((int)reasonCode);
            eventArgs.ProcessSubscription = false;
            eventArgs.CloseConnection = closeConnection;
            eventArgs.Response.ReasonCode = reasonCode;
            eventArgs.Response.ReasonString = reasonString;
            eventArgs.ReasonString = reasonString;
        }
    }

    /// <summary>Provides short answers for removed subscriptions.</summary>
    /// <param name="eventArgs">The event data.</param>
    extension(InterceptingUnsubscriptionEventArgs eventArgs)
    {
        /// <summary>Rejects the removal, so that the subscription remains.</summary>
        /// <param name="reasonCode">The reason that an MQTT 5 client receives.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reject(MqttUnsubscribeReasonCode reasonCode) => eventArgs.Reject(reasonCode, null, false);

        /// <summary>Rejects the removal, so that the subscription remains.</summary>
        /// <param name="reasonCode">The reason that an MQTT 5 client receives.</param>
        /// <param name="reasonString">The explanation that an MQTT 5 client receives, if any.</param>
        /// <param name="closeConnection">Whether to close the connection of the client.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
        public void Reject(MqttUnsubscribeReasonCode reasonCode, string? reasonString, bool closeConnection)
        {
            ThrowIfSuccess((int)reasonCode);
            eventArgs.ProcessUnsubscription = false;
            eventArgs.CloseConnection = closeConnection;
            eventArgs.Response.ReasonCode = reasonCode;
            eventArgs.Response.ReasonString = reasonString;
        }
    }

    /// <summary>Provides short answers for connecting clients.</summary>
    /// <param name="eventArgs">The event data.</param>
    extension(ValidatingConnectionEventArgs eventArgs)
    {
        /// <summary>Rejects the connection.</summary>
        /// <param name="reasonCode">The reason that the client receives.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reject(MqttConnectReasonCode reasonCode) => eventArgs.Reject(reasonCode, null);

        /// <summary>Rejects the connection.</summary>
        /// <param name="reasonCode">The reason that the client receives.</param>
        /// <param name="reasonString">The explanation that an MQTT 5 client receives, if any.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
        public void Reject(MqttConnectReasonCode reasonCode, string? reasonString)
        {
            ThrowIfSuccess((int)reasonCode);
            eventArgs.ReasonCode = reasonCode;
            eventArgs.ReasonString = reasonString;
        }
    }

    /// <summary>Requires a reason code that reports a failure.</summary>
    /// <param name="reasonCode">The reason code.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="reasonCode"/> reports success.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ThrowIfSuccess(int reasonCode) =>
        ArgumentOutOfRangeException.ThrowIfLessThan(reasonCode, FirstFailureCode);
}
