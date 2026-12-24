// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.Extensions.Hosting;

#if REACTIVE_SHIM
namespace MQTTnet.Rx.AspNetCore.Reactive;
#else
namespace MQTTnet.Rx.AspNetCore;
#endif

/// <summary>Provides return-preserving MQTTnet ASP.NET Core hosting extensions.</summary>
public static class MqttAspNetCoreHostingExtensions
{
    /// <summary>Provides hosted MQTT server configuration.</summary>
    /// <param name="app">The application builder.</param>
    extension(IApplicationBuilder app)
    {
        /// <summary>Configures the hosted MQTT server resolved from application services.</summary>
        /// <param name="configure">The server configuration callback.</param>
        /// <returns>The same application builder.</returns>
        public IApplicationBuilder ConfigureMqttServer(Action<MqttServer> configure)
        {
            _ = app.UseMqttServer(configure);
            return app;
        }

        /// <summary>Attaches a resource, such as a subscription, to the hosted MQTT server.</summary>
        /// <param name="attach">Creates the resource before the server starts.</param>
        /// <returns>The same application builder.</returns>
        /// <remarks>The resource is disposed when the application has stopped.</remarks>
        public IApplicationBuilder AttachToMqttServer(Func<MqttServer, IDisposable> attach)
        {
            ArgumentNullException.ThrowIfNull(attach);
            var resource = attach(app.ApplicationServices.GetRequiredService<MqttServer>());
            _ = app.ApplicationServices.GetRequiredService<IHostApplicationLifetime>().ApplicationStopped.UnsafeRegister(
                static state => ((IDisposable)state!).Dispose(),
                resource);
            return app;
        }
    }

    /// <summary>Provides MQTT connection middleware configuration.</summary>
    /// <param name="builder">The connection builder.</param>
    extension(IConnectionBuilder builder)
    {
        /// <summary>Adds the MQTT connection handler to a connection pipeline.</summary>
        /// <returns>The same connection builder.</returns>
        public IConnectionBuilder UseMqttConnectionHandler()
        {
            _ = builder.UseMqtt();
            return builder;
        }
    }

    /// <summary>Provides MQTT endpoint mapping.</summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>Maps an MQTT WebSocket endpoint.</summary>
        /// <param name="pattern">The endpoint route pattern.</param>
        /// <returns>The same endpoint route builder.</returns>
        public IEndpointRouteBuilder MapMqttEndpoint(string pattern)
        {
            endpoints.MapMqtt(pattern);
            return endpoints;
        }

        /// <summary>Maps an MQTT WebSocket endpoint with connection options.</summary>
        /// <param name="pattern">The endpoint route pattern.</param>
        /// <param name="configure">Configures the transports, the buffers and the WebSocket.</param>
        /// <returns>A builder for endpoint conventions, for example an authorization policy.</returns>
        /// <remarks>The endpoint selects the MQTT WebSocket subprotocol unless the callback replaces the selector.</remarks>
        public ConnectionEndpointRouteBuilder MapMqttEndpoint(
            string pattern,
            Action<HttpConnectionDispatcherOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            return endpoints.MapConnectionHandler<MqttConnectionHandler>(
                pattern,
                options =>
                {
                    options.WebSockets.SubProtocolSelector = MqttSubProtocolSelector.SelectSubProtocol;
                    configure(options);
                });
        }

        /// <summary>Maps an endpoint that passes WebSockets to the registered <see cref="MqttWebSocketServerAdapter"/>.</summary>
        /// <param name="pattern">The endpoint route pattern.</param>
        /// <returns>A builder for endpoint conventions, for example an authorization policy.</returns>
        /// <remarks>
        /// The application needs <c>WithMqttWebSocketServerAdapter</c> in its services and <c>UseWebSockets</c> before its
        /// endpoints. A request that is not a WebSocket request receives status code 400. Open WebSockets are aborted when the
        /// application stops.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IEndpointConventionBuilder MapMqttWebSocket(string pattern) => endpoints.Map(pattern, AcceptWebSocketAsync);
    }

    /// <summary>Accepts one WebSocket and serves it until its MQTT connection ends.</summary>
    /// <param name="context">The request.</param>
    /// <returns>A task that represents the connection.</returns>
    private static async Task AcceptWebSocketAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var adapter = context.RequestServices.GetRequiredService<MqttWebSocketServerAdapter>();
        using var webSocket = await context.WebSockets
            .AcceptWebSocketAsync(MqttSubProtocolSelector.SelectSubProtocol(context.Request))
            .ConfigureAwait(false);

        // The application cannot stop while a request is running.
        var stopping = context.RequestServices.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        await MqttWebSocketConnection.RunAsync(adapter, webSocket, context, stopping).ConfigureAwait(false);
    }
}
