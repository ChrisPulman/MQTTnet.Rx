// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MQTTnet.Rx.Client.Tests.Helpers;

/// <summary>Runs an ASP.NET Core application on a loopback port.</summary>
/// <param name="application">The running application.</param>
/// <param name="port">The loopback port.</param>
internal sealed class MqttWebHost(WebApplication application, int port) : IAsyncDisposable
{
    /// <summary>Gets the services of the application.</summary>
    internal IServiceProvider Services => application.Services;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask DisposeAsync() => application.DisposeAsync();

    /// <summary>Starts an application.</summary>
    /// <param name="configureServices">Adds services.</param>
    /// <param name="configureKestrel">Opens the listener.</param>
    /// <param name="configureApplication">Adds middleware and endpoints.</param>
    /// <returns>The running host.</returns>
    internal static async Task<MqttWebHost> StartAsync(
        Action<IServiceCollection> configureServices,
        Action<KestrelServerOptions, int> configureKestrel,
        Action<WebApplication> configureApplication)
    {
        var port = ServerTestSupport.ReservePort();
        var builder = WebApplication.CreateSlimBuilder();
        _ = builder.Logging.ClearProviders();
        _ = builder.WebHost.ConfigureKestrel(options => configureKestrel(options, port));
        configureServices(builder.Services);
        var application = builder.Build();
        configureApplication(application);
        await application.StartAsync().ConfigureAwait(false);
        return new(application, port);
    }

    /// <summary>Starts an application that serves HTTP.</summary>
    /// <param name="configureServices">Adds services.</param>
    /// <param name="configureApplication">Adds middleware and endpoints.</param>
    /// <returns>The running host.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task<MqttWebHost> StartAsync(
        Action<IServiceCollection> configureServices,
        Action<WebApplication> configureApplication) =>
        StartAsync(configureServices, static (options, port) => options.Listen(IPAddress.Loopback, port), configureApplication);

    /// <summary>Connects a client over a WebSocket.</summary>
    /// <param name="path">The endpoint path.</param>
    /// <returns>The connected client.</returns>
    internal async Task<IMqttClient> ConnectWebSocketAsync(string path)
    {
        var client = new MqttClientFactory().CreateMqttClient();
        try
        {
            var options = new MqttClientOptionsBuilder()
                .WithWebSocketServer(builder => builder.WithUri(GetUri("ws", path).ToString()))
                .Build();
            using var cancellation = new CancellationTokenSource(ServerTestSupport.Timeout);
            _ = await client.ConnectAsync(options, cancellation.Token).ConfigureAwait(false);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Stops the application.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task StopAsync() => application.StopAsync();

    /// <summary>Gets an address of the application.</summary>
    /// <param name="scheme">The URI scheme.</param>
    /// <param name="path">The endpoint path.</param>
    /// <returns>The address.</returns>
    internal Uri GetUri(string scheme, string path) => new($"{scheme}://{IPAddress.Loopback}:{port}{path}");
}
