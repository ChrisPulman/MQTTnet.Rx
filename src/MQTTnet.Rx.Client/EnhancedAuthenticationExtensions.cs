// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Protocol;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using ReactiveUI.Primitives.Reactive;
using ReactiveUI.Primitives.Reactive.Signals;
#else
using ReactiveUI.Primitives.Signals;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides delegate and observable operations for MQTT 5 enhanced authentication.</summary>
public static class EnhancedAuthenticationExtensions
{
    /// <summary>Provides authentication operations for MQTT clients.</summary>
    /// <param name="client">The MQTT client.</param>
    extension(IMqttClient client)
    {
        /// <summary>Starts to authenticate again without closing the connection.</summary>
        /// <param name="data">The authentication data.</param>
        /// <returns>A value when the request has been sent. The handler of the client receives the broker answer.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Reauthenticate(byte[]? data) => client.Reauthenticate(data, null);

        /// <summary>Starts to authenticate again without closing the connection.</summary>
        /// <param name="data">The authentication data.</param>
        /// <param name="reason">The reason to send to the broker.</param>
        /// <returns>A value when the request has been sent. The handler of the client receives the broker answer.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Reauthenticate(byte[]? data, string? reason) =>
            client.SendEnhancedAuthenticationExchangeData(CreateReauthentication(data, reason));

        /// <summary>Starts to authenticate again asynchronously without closing the connection.</summary>
        /// <param name="data">The authentication data.</param>
        /// <returns>A value when the request has been sent. The handler of the client receives the broker answer.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveReauthenticate(byte[]? data) => client.ObserveReauthenticate(data, null);

        /// <summary>Starts to authenticate again asynchronously without closing the connection.</summary>
        /// <param name="data">The authentication data.</param>
        /// <param name="reason">The reason to send to the broker.</param>
        /// <returns>A value when the request has been sent. The handler of the client receives the broker answer.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveReauthenticate(byte[]? data, string? reason) =>
            client.ObserveSendEnhancedAuthenticationExchangeData(CreateReauthentication(data, reason));
    }

    /// <summary>Provides authentication operations for synchronous client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservable<IMqttClient> clients)
    {
        /// <summary>Starts to authenticate each client again without closing its connection.</summary>
        /// <param name="data">The authentication data.</param>
        /// <param name="reason">The reason to send to the broker.</param>
        /// <returns>A value for each request that has been sent.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Reauthenticate(byte[]? data, string? reason) =>
            clients.SelectMany(client => client.Reauthenticate(data, reason));
    }

    /// <summary>Provides authentication operations for asynchronous client sequences.</summary>
    /// <param name="clients">The client sequence.</param>
    extension(IObservableAsync<IMqttClient> clients)
    {
        /// <summary>Starts to authenticate each client again without closing its connection.</summary>
        /// <param name="data">The authentication data.</param>
        /// <param name="reason">The reason to send to the broker.</param>
        /// <returns>A value for each request that has been sent.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> Reauthenticate(byte[]? data, string? reason) =>
            clients.SelectMany(client => client.ObserveReauthenticate(data, reason));
    }

    /// <summary>Provides enhanced authentication settings for client options.</summary>
    /// <param name="builder">The client options builder.</param>
    extension(MqttClientOptionsBuilder builder)
    {
        /// <summary>Handles each AUTH packet of the broker with a delegate.</summary>
        /// <param name="handler">
        /// The delegate to run. It answers a challenge with <c>Send</c>. A failed delegate closes the connection.
        /// </param>
        /// <returns>The builder.</returns>
        public MqttClientOptionsBuilder WithEnhancedAuthenticationHandler(
            Func<MqttEnhancedAuthenticationEventArgs, CancellationToken, Task> handler)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(handler);
            return builder.WithEnhancedAuthenticationHandler(new DelegateEnhancedAuthenticationHandler(handler));
        }

        /// <summary>Selects an authentication method and handles each AUTH packet of the broker with a delegate.</summary>
        /// <param name="method">The name of the authentication method.</param>
        /// <param name="initialData">The authentication data of the CONNECT packet.</param>
        /// <param name="handler">
        /// The delegate to run. It answers a challenge with <c>Send</c>. A failed delegate closes the connection.
        /// </param>
        /// <returns>The builder.</returns>
        public MqttClientOptionsBuilder WithEnhancedAuthentication(
            string method,
            byte[]? initialData,
            Func<MqttEnhancedAuthenticationEventArgs, CancellationToken, Task> handler)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentException.ThrowIfNullOrEmpty(method);
            return builder.WithEnhancedAuthentication(method, initialData).WithEnhancedAuthenticationHandler(handler);
        }
    }

    /// <summary>Provides observable operations for an authentication exchange.</summary>
    /// <param name="args">The authentication exchange.</param>
    extension(MqttEnhancedAuthenticationEventArgs args)
    {
        /// <summary>Continues the exchange with authentication data.</summary>
        /// <param name="data">The authentication data.</param>
        /// <returns>A value when the data has been sent.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxUnit> Send(byte[] data) =>
            args.Send(new SendMqttEnhancedAuthenticationDataOptions { Data = data });

        /// <summary>Continues the exchange with authentication data, a reason and user properties.</summary>
        /// <param name="options">The content to send.</param>
        /// <returns>A value when the data has been sent.</returns>
        public IObservable<RxUnit> Send(SendMqttEnhancedAuthenticationDataOptions options)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(options);
            return Signal.FromAsync(async cancellationToken =>
            {
                await SendAsync(args, options, cancellationToken).ConfigureAwait(false);
                return RxUnit.Default;
            });
        }

        /// <summary>Waits for the next AUTH packet of the broker.</summary>
        /// <returns>The received authentication data.</returns>
        public IObservable<ReceiveMqttEnhancedAuthenticationDataResult> Receive()
        {
            ArgumentNullException.ThrowIfNull(args);
            return Signal.FromAsync(cancellationToken => ReceiveAsync(args, cancellationToken));
        }

        /// <summary>Continues the exchange with authentication data asynchronously.</summary>
        /// <param name="data">The authentication data.</param>
        /// <returns>A value when the data has been sent.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservableAsync<RxUnit> ObserveSend(byte[] data) =>
            args.ObserveSend(new SendMqttEnhancedAuthenticationDataOptions { Data = data });

        /// <summary>Continues the exchange with authentication data, a reason and user properties asynchronously.</summary>
        /// <param name="options">The content to send.</param>
        /// <returns>A value when the data has been sent.</returns>
        public IObservableAsync<RxUnit> ObserveSend(SendMqttEnhancedAuthenticationDataOptions options)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(options);
            return CreateObservable.FromAsyncTask(cancellationToken => SendAsync(args, options, cancellationToken));
        }

        /// <summary>Waits for the next AUTH packet of the broker asynchronously.</summary>
        /// <returns>The received authentication data.</returns>
        public IObservableAsync<ReceiveMqttEnhancedAuthenticationDataResult> ObserveReceive()
        {
            ArgumentNullException.ThrowIfNull(args);
            return CreateObservable.FromAsyncTask(cancellationToken => ReceiveAsync(args, cancellationToken));
        }
    }

    /// <summary>Creates the data that starts to authenticate again.</summary>
    /// <param name="data">The authentication data.</param>
    /// <param name="reason">The reason to send to the broker.</param>
    /// <returns>The exchange data.</returns>
    private static MqttEnhancedAuthenticationExchangeData CreateReauthentication(byte[]? data, string? reason) =>
        new() { AuthenticationData = data, ReasonCode = MqttAuthenticateReasonCode.ReAuthenticate, ReasonString = reason };

    /// <summary>Sends authentication data until the caller or the connection attempt is cancelled.</summary>
    /// <param name="args">The authentication exchange.</param>
    /// <param name="options">The content to send.</param>
    /// <param name="cancellationToken">The token of the caller.</param>
    /// <returns>The task that completes when the data has been sent.</returns>
    private static async Task SendAsync(
        MqttEnhancedAuthenticationEventArgs args,
        SendMqttEnhancedAuthenticationDataOptions options,
        CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(args.CancellationToken, cancellationToken);
        await args.SendAsync(options, linked.Token).ConfigureAwait(false);
    }

    /// <summary>Receives authentication data until the caller or the connection attempt is cancelled.</summary>
    /// <param name="args">The authentication exchange.</param>
    /// <param name="cancellationToken">The token of the caller.</param>
    /// <returns>The received authentication data.</returns>
    private static async Task<ReceiveMqttEnhancedAuthenticationDataResult> ReceiveAsync(
        MqttEnhancedAuthenticationEventArgs args,
        CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(args.CancellationToken, cancellationToken);
        return await args.ReceiveAsync(linked.Token).ConfigureAwait(false);
    }
}
