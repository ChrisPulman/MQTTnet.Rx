# MQTTnet.Rx

[![License](https://img.shields.io/github/license/ChrisPulman/MQTTnet.Rx.svg)](LICENSE)
[![Build](https://github.com/ChrisPulman/MQTTnet.Rx/actions/workflows/BuildOnly.yml/badge.svg)](https://github.com/ChrisPulman/MQTTnet.Rx/actions/workflows/BuildOnly.yml)
[![MQTTnet.Rx.Client](https://img.shields.io/nuget/v/MQTTnet.Rx.Client.svg?style=flat-square&label=client)](https://www.nuget.org/packages/MQTTnet.Rx.Client)
[![MQTTnet.Rx.Server](https://img.shields.io/nuget/v/MQTTnet.Rx.Server.svg?style=flat-square&label=server)](https://www.nuget.org/packages/MQTTnet.Rx.Server)
[![MQTTnet.Rx.AspNetCore](https://img.shields.io/nuget/v/MQTTnet.Rx.AspNetCore.svg?style=flat-square&label=aspnetcore)](https://www.nuget.org/packages/MQTTnet.Rx.AspNetCore)

<p>
  <a href="https://github.com/ChrisPulman/MQTTnet.Rx">
    <img alt="MQTTnet.Rx" src="https://github.com/ChrisPulman/MQTTnet.Rx/blob/main/Images/InfoGraphic.png" height="400" />
  </a>
</p>

MQTTnet.Rx adds reactive client, broker, resilience, payload, topic, and industrial-device APIs to MQTTnet 5. It supports ordinary `IObservable<T>` pipelines and cancellation-aware `IObservableAsync<T>` pipelines without making application code own MQTT event-handler plumbing.

The package family provides:

- shared, reference-counted MQTT client and server lifetimes;
- observable publish, subscribe, discovery, connection, packet, and broker-event APIs;
- a resilient MQTT client with reconnect policies, an outbound queue, file storage, and subscription synchronization;
- MQTT 5 request and response, shared subscriptions, topic aliases, manual acknowledgement, and broker limits;
- topic filtering, named topic-value extraction, JSON conversion, and payload helpers;
- low-allocation pooled-payload, batching, throttling, sampling, and back-pressure helpers;
- packet inspection, packet traces, and MQTTnet log messages as observables;
- TLS, WebSocket, Azure IoT Hub/Event Grid, AWS IoT Core, enhanced authentication, session, connection, and Last Will helpers;
- fluent ASP.NET Core dependency-injection, endpoint, connection, hosted-server, and reactive connection APIs;
- RPC requests and responses, and topic templates;
- MQTT bridges for Allen-Bradley, Mitsubishi, Modbus, Omron, Siemens S7, serial ports, and TwinCAT.

MQTTnet 5 removed `ManagedClient`. Use the `IResilientMqttClient` implementation supplied by `MQTTnet.Rx.Client` when an application needs automatic reconnection and an outbound queue. All libraries are marked as compatible with [Native AOT](#native-aot-and-trimming).

## Contents

- [Packages and compatibility](#packages-and-compatibility)
  - [Native AOT and trimming](#native-aot-and-trimming)
- [Install](#install)
- [Core concepts](#core-concepts)
- [MQTT client](#mqtt-client)
- [Resilient client](#resilient-client)
- [Payloads, JSON, and topics](#payloads-json-and-topics)
- [Connection configuration and Last Will](#connection-configuration-and-last-will)
- [Low-allocation APIs](#low-allocation-apis)
- [Diagnostics](#diagnostics)
- [MQTT server](#mqtt-server)
- [ASP.NET Core hosting](#aspnet-core-hosting)
- [Industrial bridges](#industrial-bridges)
- [Bulk and structured industrial data](#bulk-and-structured-industrial-data)
- [Low-level MQTT operations](#low-level-mqtt-operations)
- [MQTT extension packages](#mqtt-extension-packages)
- [MQTTnet.Rx Toolkit](#mqttnetrx-toolkit)
- [Public API reference](#public-api-reference)
  - [`MQTTnet.Rx.Client`](#mqttnetrxclient-api)
  - [`MQTTnet.Rx.Server`](#mqttnetrxserver-api)
  - [`MQTTnet.Rx.AspNetCore`](#mqttnetrxaspnetcore-api)
  - [Extension packages](#mqttnetrxextensionsrpc-api)
  - [Industrial packages](#mqttnetrxabplc-api)
- [Upgrade notes](#upgrade-notes)
- [Building the repository](#building-the-repository)
- [Contributing](#contributing)
- [License](#license)

## Packages and compatibility

### Package matrix

Choose one column for an application. A `.Reactive` package compiles the same source as its lean sibling and changes the public namespace and reactive dependency aliases. Do not install both variants of the same component unless a deliberate interop boundary requires them.

| Capability | Lean package | System.Reactive-compatible package | Lean namespace | `.Reactive` namespace |
| --- | --- | --- | --- | --- |
| MQTT client, resilience, payloads, topics | `MQTTnet.Rx.Client` | `MQTTnet.Rx.Client.Reactive` | `MQTTnet.Rx.Client` | `MQTTnet.Rx.Client.Reactive` |
| MQTT broker/server | `MQTTnet.Rx.Server` | `MQTTnet.Rx.Server.Reactive` | `MQTTnet.Rx.Server` | `MQTTnet.Rx.Server.Reactive` |
| Request/response RPC | `MQTTnet.Rx.Extensions.Rpc` | `MQTTnet.Rx.Extensions.Rpc.Reactive` | `MQTTnet.Rx.Extensions.Rpc` | `MQTTnet.Rx.Extensions.Rpc.Reactive` |
| MQTT topic templates | `MQTTnet.Rx.Extensions.TopicTemplate` | `MQTTnet.Rx.Extensions.TopicTemplate.Reactive` | `MQTTnet.Rx.Extensions.TopicTemplate` | `MQTTnet.Rx.Extensions.TopicTemplate.Reactive` |
| ASP.NET Core hosting | `MQTTnet.Rx.AspNetCore` | `MQTTnet.Rx.AspNetCore.Reactive` | `MQTTnet.Rx.AspNetCore` | `MQTTnet.Rx.AspNetCore.Reactive` |
| Allen-Bradley | `MQTTnet.Rx.ABPlc` | `MQTTnet.Rx.ABPlc.Reactive` | `MQTTnet.Rx.ABPlc` | `MQTTnet.Rx.ABPlc.Reactive` |
| Mitsubishi | `MQTTnet.Rx.Mitsubishi` | `MQTTnet.Rx.Mitsubishi.Reactive` | `MQTTnet.Rx.Mitsubishi` | `MQTTnet.Rx.Mitsubishi.Reactive` |
| Modbus | `MQTTnet.Rx.Modbus` | `MQTTnet.Rx.Modbus.Reactive` | `MQTTnet.Rx.Modbus` | `MQTTnet.Rx.Modbus.Reactive` |
| Omron | `MQTTnet.Rx.OmronPlc` | `MQTTnet.Rx.OmronPlc.Reactive` | `MQTTnet.Rx.OmronPlc` | `MQTTnet.Rx.OmronPlc.Reactive` |
| Siemens S7 | `MQTTnet.Rx.S7Plc` | `MQTTnet.Rx.S7Plc.Reactive` | `MQTTnet.Rx.S7Plc` | `MQTTnet.Rx.S7Plc.Reactive` |
| Serial port | `MQTTnet.Rx.SerialPort` | `MQTTnet.SerialPort.Reactive` | `MQTTnet.Rx.SerialPort` | `MQTTnet.Rx.SerialPort.Reactive` |
| TwinCAT | `MQTTnet.Rx.TwinCAT` | `MQTTnet.TwinCATRx.Reactive` | `MQTTnet.Rx.TwinCAT` | `MQTTnet.Rx.TwinCAT.Reactive` |

The SerialPort and TwinCAT reactive package IDs retain their historical names; their namespaces follow the consistent `MQTTnet.Rx.*.Reactive` pattern.

All packages target .NET 10 and .NET 11. TwinCAT targets `net10.0-windows10.0.19041` and `net11.0-windows10.0.19041`.

Industrial packages bring in the matching `IoT-Driver.*` package and `MQTTnet.Rx.Client` transitively. Their `.Reactive` siblings bring in the matching `IoT-Driver.*.Reactive` and client `.Reactive` packages.

The ASP.NET Core packages bring in the matching `MQTTnet.Rx.Server` family transitively. Import both the ASP.NET Core and Server namespace when configuring the base `MqttServer` supplied to `UseMqttServer` callbacks.

### Lean or `.Reactive`?

Both families use BCL `System.IObservable<T>`. The differences are the implementation package and the types used for completion values and scheduling:

| Concern | Lean family | `.Reactive` family |
| --- | --- | --- |
| Core package | `ReactiveUI.Primitives` | `ReactiveUI.Primitives.Reactive` |
| Async package | `ReactiveUI.Primitives.Async` | `ReactiveUI.Primitives.Async.Reactive` |
| Unit value | `ReactiveUI.Primitives.RxVoid` | `System.Reactive.Unit` |
| Timed scheduler | `ReactiveUI.Primitives.Concurrency.ISequencer` | `System.Reactive.Concurrency.IScheduler` |
| Grouped sequence | `MQTTnet.Rx.Client.Linq.IGroupedObservable<TKey,T>` | `System.Reactive.Linq.IGroupedObservable<TKey,T>` |

Use the lean package in a Primitives-first application. Use `.Reactive` in an application already based on System.Reactive. Most examples below use the lean family; for `.Reactive`, change the package and the `MQTTnet.Rx.*` namespace to its `.Reactive` counterpart, then import System.Reactive operators as usual.

Industrial `.Reactive` packages also use the matching reactive driver namespace: `IoT.Driver.ABPlcRx.Reactive`, `IoT.Driver.MitsubishiRx.Reactive`, `IoT.Driver.ModbusRx.Reactive`, `IoT.Driver.OmronPlcRx.Reactive`, `IoT.Driver.S7PlcRx.Reactive`, `IoT.Driver.Serial.Reactive`, or `IoT.Driver.TwinCATRx.Reactive`. Keep `IoT.Driver.Core` and `ReactiveUI.Primitives.Async` imports unchanged, and replace `CP.Collections` with `CP.Collections.Reactive`.

This is the System.Reactive counterpart of the basic connected-client pipeline:

```csharp
using MQTTnet.Rx.Client.Reactive;
using System.Reactive.Linq;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var status = clients.ConnectionStatus().Subscribe(
    connected => Console.WriteLine($"Connected: {connected}"),
    error => Console.Error.WriteLine(error));
```

The public conversion boundary is available in both families:

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives.Async;

IObservable<string> classic = GetClassicMessages();
IObservableAsync<string> asynchronous = classic.ToSignal();
IObservable<string> roundTrip = asynchronous.ToObservable();

static IObservable<string> GetClassicMessages() =>
    ReactiveUI.Primitives.Signals.Signal.Return("ready");
```

`ToSignal` and `ToObservable` preserve notification order and dispose the underlying subscription when the converted subscription ends.

### Native AOT and trimming

All library packages, lean and `.Reactive`, are marked as AOT compatible (`IsAotCompatible`), and their code builds without trim and AOT warnings. A few members need reflection. Use the alternative in a trimmed or Native AOT application:

| Member | Reason | Alternative |
| --- | --- | --- |
| `ToObject<T>` with your own converter | A converter that calls the reflection-based `JsonSerializer` gets the compiler warning in your code. | `ToObject<T>(JsonTypeInfo<T>)` |
| `WithLastWillJson<T>` without type information | Compiler warning | `WithLastWillJson<T>` with a `JsonTypeInfo<T>` |
| Modbus `Serialize` and `DeSerialize<T>` without type information | Compiler warning | The overloads with a `JsonTypeInfo<T>` |
| TwinCAT `PublishTcPlcTag` and `PublishTcPlcRead` with structures that your application defines | The value is not published. | The overloads with a `JsonTypeInfo<T>` |
| TwinCAT `SubscribeTcStructWrite`, and `PublishTcStructure` with its own ADS connection | Compiler warning | none |
| `PublishABPlcTags` and `PublishS7PlcTags` with types that your application defines | The value is not published. | The overloads with a payload formatter |

The rows without a compiler warning matter only when reflection-based JSON is off, which is the default in a trimmed application.

The device drivers come from other packages and are not annotated for trimming. Publishing an application with Native AOT gives these results:

| Driver | Result |
| --- | --- |
| Modbus | No warnings |
| Omron, Mitsubishi | No warnings, but the drivers make no promise |
| Siemens S7 | Warnings for logical tags, structure and class types, and the import of a symbol table |
| Allen-Bradley | Warnings for tags of types that your application defines |
| Serial port | Warnings for the value converter of the driver |
| TwinCAT | More than 100 warnings. The driver creates types at run time, so an ADS connection does not work in a Native AOT application. |

Test these parts in the published application before you depend on them.

The repository checks the client, server, RPC, and topic-template packages with `src/eng/aot-smoke.cs`. The program sends messages through a broker in the same process, answers an RPC request, and saves and restores both message stores. The build workflow publishes it as a native program and runs it:

```bash
dotnet publish src/eng/aot-smoke.cs --output artifacts/aot-smoke
./artifacts/aot-smoke/aot-smoke
```

## Install

Install the smallest top-level package that supplies the required feature. NuGet restores its MQTTnet, Primitives, client, and driver dependencies.

```bash
dotnet add package MQTTnet.Rx.Client
dotnet add package MQTTnet.Rx.Server
dotnet add package MQTTnet.Rx.AspNetCore
dotnet add package MQTTnet.Rx.Extensions.Rpc
dotnet add package MQTTnet.Rx.Extensions.TopicTemplate

dotnet add package MQTTnet.Rx.ABPlc
dotnet add package MQTTnet.Rx.Mitsubishi
dotnet add package MQTTnet.Rx.Modbus
dotnet add package MQTTnet.Rx.OmronPlc
dotnet add package MQTTnet.Rx.S7Plc
dotnet add package MQTTnet.Rx.SerialPort
dotnet add package MQTTnet.Rx.TwinCAT
```

For a System.Reactive application, install the corresponding package from the `.Reactive` column, for example:

```bash
dotnet add package MQTTnet.Rx.Client.Reactive
dotnet add package MQTTnet.Rx.AspNetCore.Reactive
dotnet add package MQTTnet.Rx.Modbus.Reactive
dotnet add package MQTTnet.SerialPort.Reactive
dotnet add package MQTTnet.TwinCATRx.Reactive
```

The MQTT client examples expect an MQTT broker on `localhost:1883`. Run the [in-process server example](#start-a-broker-and-observe-events) in a separate process, host that server in the same application, or change the endpoint to an existing MQTT 5 broker.

## Core concepts

### Pipelines are lazy

Factory and operation observables do work when subscribed. Retain and dispose the returned `IDisposable`, or `await using` the returned `IAsyncDisposable` for `IObservableAsync<T>`. Disposing the final subscription releases event handlers, broker subscriptions, and the shared client or server.

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var status = clients.ConnectionStatus().Subscribe(
    connected => Console.WriteLine($"Connected: {connected}"),
    error => Console.Error.WriteLine(error));
```

### Factory lifetime and safe sharing

One `Create.MqttClient()` or `Create.ResilientMqttClient()` sequence shares one client between its overlapping subscribers. The client is disposed when the last subscriber leaves. A later subscription to the same sequence gets a new client. Before the client is disposed, it sends a DISCONNECT packet, so the broker does not publish its Last Will.

A server factory works the same way. Overlapping `MqttServerSession` values share one running server. Releasing the last session stops and disposes the server, and a later subscription creates and starts a new one.

Do not directly dispose a client emitted by a factory sequence. Dispose its owning subscription. `MqttServerSession` is the explicit server-lifetime handle and may own additional resources through `Add`.

`WithClientOptions` and `WithResilientClientOptions` connect or start the client when a pipeline subscribes:

- Use the configured sequence directly in several pipelines, as the examples do. They share one client and one connection. A pipeline waits for a connection attempt or a start that is already running.
- `.Replay(1).RefCount()` also works. It gives the same client to pipelines that subscribe later.
- Do not share a client sequence with `.Publish().RefCount()`. A pipeline that subscribes after the client was emitted never receives it. After a failed first connection the sequence stays ended, so pipelines that retry receive nothing either.

### Synchronous and asynchronous streams

- APIs returning `IObservable<T>` use ordinary reactive subscriptions and `IDisposable`.
- APIs returning `IObservableAsync<T>` await observers, accept cancellation, and return `IAsyncDisposable` from `SubscribeAsync`.
- Methods named `Observe...` normally expose `IObservableAsync<T>`; the corresponding non-`Observe` event method normally exposes `IObservable<T>`.

### Failures and retries

Exceptions from MQTT operations flow through `OnError`/`OnErrorAsync`. Always install an error handler in long-lived production pipelines. Some operations handle failures themselves:

| Operation | What happens after a failure |
| --- | --- |
| `WithClientOptions` | The sequence ends with the error, also when the broker refuses the connection. |
| `WithAutoReconnect` | A lost connection is restored as the [reconnect policy](#raw-client-reconnect-helper) allows. Then the sequence ends with the last error. A failed first connection ends the sequence at once. |
| `SubscribeToTopic`, `SubscribeToTopics` | The connection or the subscription is tried again after about 200 ms. The delay doubles with each failure up to about 10 seconds. With `retryOnError: false` the sequence ends with the error. |
| `Publish`, `PublishMany`, and `PublishMessage` with complete messages | The sequence ends with the error. |
| `PublishMessage` with topic and payload pairs | The connection or the message is tried again, and the sequence continues. See [Publish message streams](#publish-message-streams). |
| `IResilientMqttClient` | The client connects again, also when the first connection failed, and repeats queued messages. See [Failed messages](#failed-messages). |
| MQTT-to-device bridges | The failure is reported and the bridge continues with the next message. See [Failure handling](#failure-handling). |

### Important defaults

| API | Default behavior |
| --- | --- |
| `Publish(topic, payload)` | QoS 0 (`AtMostOnce`), not retained |
| stream `PublishMessage(messages)` | QoS 2 (`ExactlyOnce`), retained |
| `SubscribeToTopic(topic)` | QoS 0, retries failures |
| `PublishMany(messages)` | no limit for messages in flight, except the Receive Maximum of the broker |
| `Request(message)` | 30-second timeout |
| `PingPeriodically()` | 30-second interval |
| raw `WithAutoReconnect()` | 5-second delay, unlimited attempts |
| resilient `AutoReconnectDelay` | 5 seconds |
| resilient `ConnectionCheckInterval` | 1 second |
| resilient `PublishRetryDelay` | 1 second, unlimited attempts |
| resilient queue limit | `int.MaxValue` |
| resilient overflow | `DropNewMessage` |
| topic discovery expiry | 1 hour |
| back-pressure queue | 1,000 messages |

## MQTT client

### Create, connect, receive, and publish

Reuse the same client sequence for related operations. Topic filters support MQTT `+` and `#` wildcards.

```csharp
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

var clients = Create.MqttClient()
    .WithClientOptions(options => options
        .WithTcpServer("localhost", 1883)
        .WithClientId("sample-client")
        .WithSessionOptions());

using var received = clients
    .SubscribeToTopic("sensors/+/temperature")
    .Subscribe(
        message => Console.WriteLine(
            $"{message.ApplicationMessage.Topic}: {message.PayloadUtf8()}"),
        error => Console.Error.WriteLine($"Receive failed: {error}"));

var outgoing = new ReplaySignal<(string Topic, string Payload)>(0);
using var published = clients
    .PublishMessage(
        outgoing,
        MqttQualityOfServiceLevel.AtLeastOnce,
        retain: false)
    .Subscribe(
        result => Console.WriteLine($"Publish result: {result.ReasonCode}"),
        error => Console.Error.WriteLine($"Publish failed: {error}"));

outgoing.OnNext(("sensors/lab/temperature", "21.4"));
```

The stream publisher accepts `(Topic, string Payload)` and `(Topic, byte[] Payload)` sequences. Raw-client overloads emit `MqttClientPublishResult`; resilient overloads emit `ApplicationMessageProcessedEventArgs`. Raw overloads also accept QoS, retain, and message-builder customization where shown in the complete API. See [Publish message streams](#publish-message-streams) for complete messages and for the handling of failures.

### Handle a failed or refused connection

A connection that fails ends the sequence with an error. A refusal by the broker is reported as `MqttClientConnectRejectedException`. Its `ConnectResult` holds the reason code and the properties of the CONNACK packet.

`WithClientOptions` accepts a builder callback or finished `MqttClientOptions`. Both forms exist for ordinary and async-observable sequences.

```csharp
using MQTTnet;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var options = new MqttClientOptionsBuilder()
    .WithTcpServer("localhost", 1883)
    .WithTimeout(TimeSpan.FromSeconds(5))
    .Build();

using var connection = Create.MqttClient()
    .WithClientOptions(options)
    .Subscribe(
        client => Console.WriteLine($"Connected: {client.IsConnected}"),
        error => Console.Error.WriteLine(error is MqttClientConnectRejectedException refusal
            ? $"Refused: {refusal.ConnectResult?.ResultCode}"
            : error.Message));
```

The timeout of the options applies to every connect and reconnect that the library starts. Use the [reconnect helper](#raw-client-reconnect-helper) to connect again after a failure.

### Async-observable client

Use `MqttClientSignal` when observers must be awaited or cancellation should stop delivery.

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives.Async;

using var cancellation = new CancellationTokenSource();

var messages = Create.MqttClientSignal()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .SubscribeToTopic("alerts/#")
    .ToUtf8String();

await using var subscription = await messages.SubscribeAsync(
    async (payload, cancellationToken) =>
    {
        await Console.Out.WriteLineAsync(payload.AsMemory(), cancellationToken);
    },
    cancellation.Token);
```

`Create.MqttClientSignal`, `ResilientMqttClientSignal`, `MqttServerSignal`, and the `ObservableAsync...` integration APIs are the async-observable entry points. The method families and overload intent mirror the synchronous APIs.

### Single MQTT operations

`ReactiveClientOperationsExtensions` supplies fluent operations on `IObservable<IMqttClient>` and `IObservableAsync<IMqttClient>`. `ReactiveClientOperations` exposes the same overloads as static forwarding methods when extension syntax is inconvenient. A directly owned `IMqttClient` also has paired ordinary/async-observable methods through `MqttClientOperationExtensions`: `Connect`/`ObserveConnect`, `Disconnect`/`ObserveDisconnect`, `Ping`/`ObservePing`, `Publish`/`ObservePublish`, `Reconnect`/`ObserveReconnect`, enhanced-authentication exchange, subscribe, try-disconnect, try-ping, and unsubscribe. Builder callbacks preserve fluent configuration without hiding the complete MQTTnet options objects.

```csharp
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var keepAlive = clients
    .PingPeriodically(TimeSpan.FromSeconds(30))
    .Subscribe(_ => Console.WriteLine("Keep-alive completed"));
using var ping = clients.Ping().Subscribe(_ => Console.WriteLine("Pong"));

using var subscribed = clients
    .Subscribe(
        ["telemetry/#", "alarms/+"],
        MqttQualityOfServiceLevel.AtLeastOnce)
    .Subscribe(result => Console.WriteLine($"Filters: {result.Items.Count}"));

using var customSubscription = clients
    .Subscribe(filter => filter
        .WithTopic("commands/#")
        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.ExactlyOnce))
    .Subscribe();

using var publishText = clients
    .Publish("status/app", "online", MqttQualityOfServiceLevel.AtLeastOnce, retain: true)
    .Subscribe(result => Console.WriteLine(result.ReasonCode));

using var publishBytes = clients
    .Publish("binary/frame", [0x01, 0x02, 0x03])
    .Subscribe();

using var publishBuilt = clients
    .Publish(builder => builder
        .WithTopic("events/custom")
        .WithPayload("created")
        .WithContentType("text/plain")
        .WithUserProperty("source", new ReadOnlyMemory<byte>("sample"u8.ToArray())))
    .Subscribe();

using var options = clients.GetOptions().Subscribe(Console.WriteLine);
using var connected = clients.ConnectionStatus().Subscribe(Console.WriteLine);
using var ready = clients.WaitForConnection(TimeSpan.FromSeconds(10)).Subscribe(client => Console.WriteLine(client.IsConnected));
using var unsubscribe = clients.Unsubscribe("telemetry/#", "alarms/+").Subscribe();
using var disconnect = clients
    .Disconnect(MqttClientDisconnectOptionsReason.NormalDisconnection)
    .Subscribe();
```

`Reconnect()` reconnects with the underlying client's previous options. `PublishMany` accepts an observable (or async-observable) of complete `MqttApplicationMessage` values and emits one publish result per message. `Properties()`, `PropertySnapshots()`/`ObservePropertySnapshots()`, `IsConnectedValue()`/`ObserveIsConnected()`, and `OptionsSnapshot()`/`ObserveOptionsSnapshot()` expose every public raw-client property. `WithAutoReconnect` is available for async-observable client sequences with configurable delay and retry count.

For a caller-owned `IMqttClient`, each direct operation is cold: constructing the observable does no network work, and subscribing performs exactly one MQTT operation. Complete MQTTnet options objects and fluent builder callbacks are both supported.

| Operation family | Ordinary observable | Async-observable | Result |
| --- | --- | --- | --- |
| connect | `Connect(options/configure)` | `ObserveConnect(options/configure)` | `MqttClientConnectResult` |
| disconnect | `Disconnect(options/configure)` | `ObserveDisconnect(options/configure)` | completion value |
| ping / safe ping | `Ping()`, `TryPing()` | `ObservePing()`, `ObserveTryPing()` | completion value / `bool` |
| publish | `Publish(message/configure)` | `ObservePublish(message/configure)` | `MqttClientPublishResult` |
| binary / sequence / string publish | `PublishBinary`, `PublishSequence`, `PublishString` | corresponding `Observe...` method | `MqttClientPublishResult` |
| reconnect | `Reconnect()` | `ObserveReconnect()` | completion value |
| enhanced authentication | `SendEnhancedAuthenticationExchangeData` | `ObserveSendEnhancedAuthenticationExchangeData` | completion value |
| subscribe / unsubscribe | `Subscribe`, `Unsubscribe` | `ObserveSubscribe`, `ObserveUnsubscribe` | MQTTnet result object |
| safe disconnect | `TryDisconnect` | `ObserveTryDisconnect` | `bool` |

```csharp
using System.Buffers;
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var factory = new MqttClientFactory();
using var client = factory.CreateMqttClient();

IObservable<MqttClientConnectResult> connect = client.Connect(options => options
    .WithTcpServer("localhost", 1883)
    .WithClientId("direct-client"));

IObservable<MqttClientPublishResult> publish = client.PublishSequence(
    "telemetry/frame",
    new ReadOnlySequence<byte>(new byte[] { 0x01, 0x02, 0x03 }),
    MqttQualityOfServiceLevel.AtLeastOnce,
    retain: false);

using var state = client.PropertySnapshots().Subscribe(snapshot =>
    Console.WriteLine($"Connected={snapshot.IsConnected}; options={snapshot.Options?.ClientId}"));

// Subscribing starts the operation. Compose connect and publish with the
// application's preferred reactive operators when strict ordering is required.
using var connection = connect.Subscribe(result => Console.WriteLine(result.ResultCode));
```

### Publish message streams

`PublishMessage` and `PublishMany` publish a sequence of messages. Each message is published once, in the order of the sequence. A reconnected client does not publish earlier messages again. Messages that arrive before the first client wait in memory.

```csharp
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

using var messages = new Signal<MqttApplicationMessage>();
var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .WithAutoReconnect(MqttReconnectPolicy.Exponential(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), 0));

using var publishing = clients
    .PublishMany(messages, maxInFlight: 10)
    .Subscribe(
        result => Console.WriteLine(result.ReasonCode),
        error => Console.Error.WriteLine(error));

messages.OnNext(new MqttApplicationMessageBuilder()
    .WithTopic("plant/line1/state")
    .WithPayload("running")
    .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
    .Build());
```

| Method | Input | A message that cannot be published |
| --- | --- | --- |
| `PublishMessage` | `(Topic, string Payload)` or `(Topic, byte[] Payload)` | is tried up to three times on a connected client. The result then has the reason code `UnspecifiedError`, and the next message follows. A lost connection does not count as an attempt. |
| `PublishMessage` | `MqttApplicationMessage`, sent with all its properties | ends the sequence with an error. |
| `PublishMany` | `MqttApplicationMessage`, for raw clients, with an optional `maxInFlight` | ends the sequence with an error. |

- `maxInFlight` limits the messages that are published at the same time. `1` keeps the results in the order of the messages. The Receive Maximum of the broker also applies to clients that this library connected.
- A refusal by the broker is a result, not an error. Check its `ReasonCode`.
- `PublishMessage` can send a message again when the connection was lost before the acknowledgement arrived. Use QoS 2 or idempotent consumers when duplicates matter.
- After disposal, waiting messages are dropped. Messages in flight have two seconds to finish.
- The number of waiting messages is not limited, and they are kept only in memory. Limit the message sequence when the broker can be away for a long time, or use the [resilient client](#resilient-client).

### Request and response

`Request` publishes a message with a response topic and correlation data, and emits the matching response. `Respond` answers the requests of a topic filter. Both need MQTT 5.

```csharp
using MQTTnet;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var factory = new MqttClientFactory();

using var device = factory.CreateMqttClient();
using var responder = device
    .Respond("devices/+/time", (request, cancellationToken) => Task.FromResult(
        new MqttApplicationMessageBuilder()
            .WithTopic(request.Topic)
            .WithPayload(DateTimeOffset.UtcNow.ToString("O"))
            .Build()))
    .Subscribe(result => Console.WriteLine(
        result.IsSuccess ? $"Answered {result.Request.Topic}" : $"Failed: {result.Error}"));
await device.ConnectAsync(CreateOptions());

using var client = factory.CreateMqttClient();
await client.ConnectAsync(CreateOptions());

var question = new MqttApplicationMessageBuilder().WithTopic("devices/clock/time").Build();
using var answer = client
    .Request(question, new MqttRequestOptions { Timeout = TimeSpan.FromSeconds(5) })
    .Subscribe(
        response => Console.WriteLine(response.ConvertPayloadToString()),
        error => Console.Error.WriteLine(error.Message));

Console.ReadLine();

static MqttClientOptions CreateOptions() =>
    new MqttClientOptionsBuilder().WithTcpServer("localhost", 1883).Build();
```

- `Request` ends with a `TimeoutException` when no response arrives within `MqttRequestOptions.Timeout`. The time covers the subscription, the publication, and the response.
- Each request uses its own response topic below `ResponseTopicPrefix` and unsubscribes from it at the end. Set `ResponseTopic` to share one topic between requests; the client then stays subscribed to it.
- The responder replaces the topic and the correlation data of the message that the handler returns. A handler that throws produces an `MqttRespondResult` with an `Error` and does not end the sequence.
- The responder handles requests concurrently and stays subscribed across reconnects. Start it before its client connects, as in the example, so that it works from the first connection on. `ConnectAsync` does not wait for its subscription, and a request that arrives earlier gets no answer.
- The responder ends with an `MqttCommunicationTimedOutException` when the broker does not answer its SUBSCRIBE within `MqttClientOptions.Timeout`.
- Do not use the topic filter of a responder for another subscription of the same client. The responder unsubscribes from it at the end.
- Do not wait for a response inside a message handler of the same client. MQTTnet delivers the response only after the handler has returned.
- `ObserveRequest` and `ObserveRespond` are the async-observable forms. The operations also exist for resilient clients and for client sequences such as `Create.MqttClient()`.

The [RPC package](#mqtt-extension-packages) offers the topic convention of MQTTnet's own RPC extension instead.

### Topic subscriptions

`SubscribeToTopic` and `SubscribeToTopics` subscribe at the broker and emit the received messages. They exist for raw and resilient clients and for ordinary and async-observable sequences.

Pipelines that use the same filter on the same client share one broker subscription. The first observer subscribes at the broker, late observers first receive the latest message, and disposal of the last observer unsubscribes. Always dispose topic subscriptions.

Use `SubscribeToNewMessages` when an old message must not cause an action, for example when each message is a command. It leaves out the messages that arrived before its first observer subscribed. While the pipeline waits for its client, at its start or after a failure of the client sequence, it has no subscription of its own. It then receives only the latest message that another pipeline of the same client and filter received in that time.

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var commands = clients
    .SubscribeToNewMessages("plant/line1/command")
    .ToUtf8String()
    .Subscribe(command => Console.WriteLine($"Run {command}"));

Console.ReadLine();
```

The broker sends retained messages for a new broker subscription. `SubscribeToNewMessages` therefore emits them when it is the first pipeline of the filter. When another pipeline already uses the filter, it leaves out the retained messages that arrived before. It emits them when the broker sends them again, for example after a reconnect without a kept session.

#### Subscription options

The overloads with only a topic use QoS 0. Other overloads accept every MQTT 5 subscription option:

```csharp
using MQTTnet;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

// One quality of service
using var alarms = clients
    .SubscribeToTopic("plant/+/alarm", MqttQualityOfServiceLevel.AtLeastOnce)
    .Subscribe(message => Console.WriteLine(message.ApplicationMessage.Topic));

using var values = clients
    .SubscribeToTopics(MqttQualityOfServiceLevel.AtLeastOnce, "plant/line1/#", "plant/line2/#")
    .ToUtf8String()
    .Subscribe(text => Console.WriteLine(text));

// Every option of a filter
using var changes = clients
    .SubscribeToTopic(filter => filter
        .WithTopic("plant/state")
        .WithExactlyOnceQoS()
        .WithNoLocal()
        .WithRetainHandling(MqttRetainHandling.DoNotSendOnSubscribe))
    .Subscribe(message => Console.WriteLine(message.ApplicationMessage.Retain));

MqttTopicFilter[] filters =
[
    new() { Topic = "orders/new", QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce },
    new() { Topic = "orders/done", RetainAsPublished = true },
];
using var orders = clients
    .SubscribeToTopics(filters)
    .Subscribe(message => Console.WriteLine(message.ApplicationMessage.Topic));

// Subscription identifier and user properties, for raw clients
var subscribeOptions = new MqttClientSubscribeOptionsBuilder()
    .WithTopicFilter("stock/#")
    .WithSubscriptionIdentifier(7)
    .Build();
using var stock = clients
    .SubscribeToTopics(subscribeOptions)
    .Subscribe(message => Console.WriteLine(message.ApplicationMessage.Topic));

Console.ReadLine();
```

Pipelines that share a broker subscription also share its options:

- The subscription uses the highest quality of service that a pipeline asks for. A pipeline that asks for a higher one makes the client subscribe again, and the broker can then send retained messages again.
- All pipelines must agree on NoLocal, RetainAsPublished, RetainHandling, and the subscription identifier. A pipeline with other values ends with an `InvalidOperationException`, also when it retries errors.
- The user properties of the first pipeline are sent.

#### Reconnects and refused subscriptions

A topic subscription belongs to the client, not to one connection. When the client connects again and the broker did not keep the session, the library subscribes again. The broker then sends retained messages again when `RetainHandling` allows it. A message that matches several filters of one call is emitted once for each filter.

A failed or refused subscription is tried again until it succeeds, and a new connection ends the current delay. With `retryOnError: false` the observer receives the failure instead. A refusal by the broker is a `MqttSubscriptionRejectedException` with the reason codes. No answer within `MqttClientOptions.Timeout` is a `MqttCommunicationTimedOutException`.

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .WithAutoReconnect(TimeSpan.FromSeconds(2));

using var subscription = clients
    .SubscribeToTopic("plant/restricted", retryOnError: false)
    .Subscribe(
        message => Console.WriteLine(message.ApplicationMessage.Topic),
        error =>
        {
            if (error is MqttSubscriptionRejectedException { SubscribeResult: { } result })
            {
                foreach (var item in result.FailedItems)
                {
                    Console.WriteLine($"{item.TopicFilter.Topic}: {item.ResultCode}");
                }
            }
        });

Console.ReadLine();
```

`IsSuccess` and `FailedItems` are also available on the results of direct `IMqttClient.SubscribeAsync` and `UnsubscribeAsync` calls.

#### Shared subscriptions

The members of a shared-subscription group divide the messages of a topic filter between them. The broker must support shared subscriptions. The MQTTnet server does not.

```csharp
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var jobs = clients
    .SubscribeToSharedTopic("workers", "jobs/+", MqttQualityOfServiceLevel.AtLeastOnce)
    .Subscribe(message => Console.WriteLine(message.ApplicationMessage.Topic));

var filter = MqttSharedSubscription.Create("workers", "jobs/+"); // $share/workers/jobs/+
if (MqttSharedSubscription.TryParse(filter, out var group, out var topicFilter))
{
    Console.WriteLine($"{group}: {topicFilter}"); // workers: jobs/+
}

Console.ReadLine();
```

`SubscribeToTopic`, `WhereTopicIsMatch`, `WhereTopicMatchesAny`, and the other topic operators also accept `$share/{group}/{filter}` directly and compare received topics with the filter part. NoLocal on a shared subscription is a protocol error in MQTT 5, so it throws an `ArgumentException`.

#### Topic discovery

`DiscoverTopics` emits the distinct topic names that it has seen and the UTC time of the last message of each. Topics without messages during the expiry time are removed. Every notification is an independent snapshot. Supply a `TimeProvider` for deterministic hosting or tests.

Without filters, `DiscoverTopics` subscribes to `#`, which does not match topics that begin with `$`. Pass the filters yourself to include the broker status topics or to watch only a part of the topic tree.

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var topics = clients
    .DiscoverTopics(["#", "$SYS/#"], TimeSpan.FromMinutes(10), TimeProvider.System)
    .Subscribe(snapshot =>
    {
        foreach (var (topic, lastSeen) in snapshot)
        {
            Console.WriteLine($"{topic} last seen {lastSeen:O}");
        }
    });
```

### Topic aliases

A topic alias replaces a repeated topic with a number and makes small, frequent messages smaller. It needs MQTT 5.

- Received messages: when `WithTopicAliasMaximum` allows the broker to use aliases, `SubscribeToTopic` and the resilient client restore the topics. Use `ResolveTopicAliases()` when you read `ApplicationMessageReceived()` yourself, and subscribe before the client connects, because a topic can only be restored after its first message.
- Published messages: `PublishWithTopicAliases` sends a topic once and then only its alias, within the limit of the broker. Topics beyond the limit are published normally. Every new connection starts with new aliases. `ObservePublishWithTopicAliases` is the async-observable form.

```csharp
using MQTTnet;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

using var client = new MqttClientFactory().CreateMqttClient();
using var received = client.ApplicationMessageReceived()
    .ResolveTopicAliases()
    .Subscribe(message => Console.WriteLine(message.ApplicationMessage.Topic));

var connection = await client.ConnectAsync(new MqttClientOptionsBuilder()
    .WithTcpServer("localhost", 1883)
    .WithTopicAliasMaximum(20)
    .Build());

using var readings = new Signal<MqttApplicationMessage>();
using var publishing = client
    .PublishWithTopicAliases(readings, connection.TopicAliasMaximum)
    .Subscribe(result => Console.WriteLine(result.ReasonCode));

readings.OnNext(new MqttApplicationMessageBuilder().WithTopic("plant/line1/temperature").WithPayload("20.1").Build());
readings.OnNext(new MqttApplicationMessageBuilder().WithTopic("plant/line1/temperature").WithPayload("20.2").Build());

Console.ReadLine();
```

### Acknowledge messages after processing

MQTTnet acknowledges a message when its synchronous observers return. `AcknowledgeAfter` waits for your work instead: it processes the messages one after another and acknowledges each one after its task has completed.

```csharp
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

using var client = new MqttClientFactory().CreateMqttClient();

using var orders = client.ApplicationMessageReceived()
    .AcknowledgeAfter(async (message, cancellationToken) =>
        await File.AppendAllTextAsync(
            Path.Combine(Path.GetTempPath(), "orders.log"),
            message.ApplicationMessage.ConvertPayloadToString() + Environment.NewLine,
            cancellationToken))
    .Subscribe(result => Console.WriteLine(
        result.IsAcknowledged ? "Stored" : $"Not acknowledged: {result.Error?.Message}"));

await client.ConnectAsync(new MqttClientOptionsBuilder()
    .WithTcpServer("localhost", 1883)
    .WithClientId("order-store")
    .WithCleanStart(false)
    .WithSessionExpiryInterval(3600)
    .Build());
await client.SubscribeAsync("orders/#", MqttQualityOfServiceLevel.AtLeastOnce);

Console.ReadLine();
```

- A failed message stays unacknowledged, and the result sequence continues. The broker delivers the message again when the client resumes its session, so keep the session as in the example.
- `AcknowledgeAfter(process, reasonCode)` refuses a failed message with a reason code instead. The broker does not deliver it again.
- For full control use `WithManualAcknowledge()` and call `Acknowledge()` or `Reject(reasonCode, reason)` once for each message. `ObserveAcknowledge` and `ObserveReject` are the asynchronous forms.
- Apply these operators directly to the received messages. Operators that queue messages, such as `ToSignal`, let MQTTnet acknowledge early unless `WithManualAcknowledge()` comes first.
- A message has one acknowledgement. When several observers share a client, let one of them acknowledge a message.

### Retained messages

`GetRetainedMessages` subscribes to a topic filter, collects the retained messages, and unsubscribes. It emits one list after the quiet period has passed without a further retained message. `ClearRetainedMessage` removes the retained message of one topic. Both exist for `IMqttClient` and for raw-client sequences, and have an `Observe...` asynchronous form.

```csharp
using MQTTnet;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var retained = clients
    .GetRetainedMessages("plant/#", TimeSpan.FromSeconds(1))
    .Subscribe(messages =>
    {
        foreach (var message in messages)
        {
            Console.WriteLine($"{message.Topic}: {message.ConvertPayloadToString()}");
        }
    });

using var cleared = clients
    .ClearRetainedMessage("plant/line9/state")
    .Subscribe(result => Console.WriteLine(result.ReasonCode));

Console.ReadLine();
```

`GetRetainedMessages` ends other subscriptions of the same client to the same filter. It fails when the connection is lost, so an incomplete list is never emitted.

### Broker capabilities

An MQTT 5 broker announces its limits when a client connects. `ServerCapabilities()` emits them for each connection, and `ToServerCapabilities()` reads them from one connect result. Values that the broker leaves out have the defaults of the MQTT specification. `Validate` lists the limits that a message or a subscription exceeds, so you can react before the broker closes the connection.

```csharp
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

using var client = new MqttClientFactory().CreateMqttClient();

using var limits = client.ServerCapabilities().Subscribe(capabilities => Console.WriteLine(
    $"QoS {capabilities.MaximumQoS}, retain {capabilities.RetainAvailable}, packet size {capabilities.MaximumPacketSize?.ToString() ?? "unlimited"}"));

var result = await client.ConnectAsync(
    new MqttClientOptionsBuilder().WithTcpServer("localhost", 1883).Build());

var message = new MqttApplicationMessageBuilder()
    .WithTopic("plant/line1/recipe")
    .WithPayload(new byte[100_000])
    .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.ExactlyOnce)
    .WithRetainFlag()
    .Build();

var violations = result.ToServerCapabilities().Validate(message);
foreach (var violation in violations)
{
    Console.WriteLine($"{violation.Capability}: {violation.Detail}");
}

if (violations.Count == 0)
{
    await client.PublishAsync(message);
}
```

A client that this library connected, for example with `WithClientOptions`, reports the limits of its current connection at once. A resilient client, and a client that you connect yourself, reports them from its next connection on, because MQTTnet does not keep the connect result. Subscribe before such a client connects. `ObserveServerCapabilities()` is the async-observable form.

MQTTnet reports the keep alive that a broker demands, but it ignores the value and can lose the connection. Every client of this library uses it. `MqttClientOptions.KeepAlivePeriod` then holds the demanded value while the connection lasts, unless your own one is shorter. For a client that you create with MQTTnet itself, call `client.UseServerKeepAlive()` before it connects.

### Raw client event streams

An emitted `IMqttClient` exposes synchronous and asynchronous bridges for all client events:

| Synchronous | Async-observable | Value |
| --- | --- | --- |
| `ApplicationMessageReceived()` | `ObserveApplicationMessageReceived()` | `MqttApplicationMessageReceivedEventArgs` |
| `Connected()` | `ObserveConnected()` | `MqttClientConnectedEventArgs` |
| `Connecting()` | `ObserveConnecting()` | `MqttClientConnectingEventArgs` |
| `Disconnected()` | `ObserveDisconnected()` | `MqttClientDisconnectedEventArgs` |
| `InspectPacket()` | `ObserveInspectPacket()` | `InspectMqttPacketEventArgs` |

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

using var client = Create.MqttFactory.CreateMqttClient();

using var connected = client.Connected().Subscribe(
    value => Console.WriteLine($"Connected: {value.ConnectResult.ResultCode}"));
using var disconnected = client.Disconnected().Subscribe(
    value => Console.WriteLine($"Disconnected: {value.Reason}"));

using var connection = client
    .Connect(options => options.WithTcpServer("localhost", 1883))
    .Subscribe(
        result => Console.WriteLine(result.ResultCode),
        error => Console.Error.WriteLine(error.Message));

Console.ReadLine();
```

Subscribing installs the corresponding MQTTnet async event handler; disposing removes it. Subscribe before the client connects to see the first connection. MQTTnet can raise `Disconnected` and packet events on several threads at once. The library delivers them one after the other, and they wait in memory while the observer is busy. See [Diagnostics](#diagnostics) for packet inspection.

## Resilient client

The resilient client owns an `IMqttClient`, connects again after failures (also after a failed first connection), restores subscriptions, and queues outbound messages. Create it with the observable factory for reactive composition or directly with `ResilientMqttClientFactory.Create` when an application already owns an `IMqttClient` and `IMqttNetLogger`.

### Configure and use

```csharp
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

var clients = Create.ResilientMqttClient()
    .WithResilientClientOptions(options => options
        .WithAutoReconnectDelay(TimeSpan.FromSeconds(5))
        .WithMaxPendingMessages(10_000)
        .WithPendingMessagesOverflowStrategy(
            MqttPendingMessagesOverflowStrategy.DropOldestQueuedMessage)
        .WithMaxTopicFiltersInSubscribeUnsubscribePackets(100)
        .WithClientOptions(client => client
            .WithTcpServer("localhost", 1883)
            .WithClientId("resilient-sample")))
    .Replay(1)
    .RefCount();

using var ready = clients.WhenReady().Subscribe(
    client => Console.WriteLine($"Ready; queued={client.PendingApplicationMessagesCount}"));

using var incoming = clients
    .SubscribeToTopic("commands/#")
    .Subscribe(message => Console.WriteLine(message.PayloadUtf8()));

var outgoing = new ReplaySignal<(string Topic, string Payload)>(0);
using var publishing = clients
    .PublishMessage(
        outgoing,
        MqttQualityOfServiceLevel.AtLeastOnce,
        retain: false)
    .Subscribe(result =>
    {
        Console.WriteLine($"Processed {result.ApplicationMessage.Id}");
        if (result.Exception is not null)
        {
            Console.Error.WriteLine(result.Exception);
        }
    });

outgoing.OnNext(("telemetry/device-01", "42"));
```

`WhenReady` immediately emits an already-connected client, then emits it after later successful connections. It is a gate for work that must not begin before a connection exists.

### Options and queue storage

`ResilientMqttClientOptions` controls the connection, the queue, and the subscriptions. `ResilientMqttClientOptionsBuilder` has a method for each option and requires MQTT client options.

| Option | Builder method | Default |
| --- | --- | --- |
| `ClientOptions` | `WithClientOptions` | required |
| `AutoReconnectDelay` | `WithAutoReconnectDelay` | 5 seconds |
| `ReconnectPolicy` | `WithReconnectPolicy` | none, uses `AutoReconnectDelay` |
| `ConnectionCheckInterval` | `WithConnectionCheckInterval` | 1 second |
| `Storage` | `WithStorage`, `WithFileStorage` | none |
| `MaxPendingMessages` | `WithMaxPendingMessages` | `int.MaxValue` |
| `PendingMessagesOverflowStrategy` | `WithPendingMessagesOverflowStrategy` | `DropNewMessage` |
| `MaxTopicFiltersInSubscribeUnsubscribePackets` | `WithMaxTopicFiltersInSubscribeUnsubscribePackets` | `int.MaxValue` |
| `PublishRetryDelay` | `WithPublishRetryDelay` | 1 second |
| `MaxPublishAttempts` | `WithMaxPublishAttempts` | 0 (no limit) |
| `ShouldRetryPublish` | `WithPublishRetryPolicy` | see [Failed messages](#failed-messages) |
| `ServerRedirectHandler` | `WithServerRedirect` | none, ignores redirects |
| `TimeProvider` | `WithTimeProvider` | `TimeProvider.System` |

`WithFileStorage` keeps the queue in a JSON file, so that queued messages survive a restart of the process:

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

using var client = Create.ResilientMqttClient()
    .WithResilientClientOptions(options => options
        .WithFileStorage("mqtt-outbox.json")
        .WithMaxPendingMessages(10_000)
        .WithClientOptions(mqtt => mqtt.WithTcpServer("localhost", 1883)))
    .Subscribe(_ => Console.WriteLine("Started"));

Console.ReadLine();
```

`FileResilientMqttClientStorage` is the class behind it:

- It writes a temporary file, flushes it to the disk, and then replaces the queue file. A crash leaves either the old or the new queue.
- It keeps the message ID, the time when the message was queued, and every MQTT property of the message.
- It renames a file that it cannot read, starts with an empty queue, and gives the new path in `UnreadableFilePath`.
- It uses source-generated JSON, so it works with trimming and Native AOT.
- Every change writes the whole queue. Limit the queue with `WithMaxPendingMessages`, and give each client its own file.

`InMemoryResilientMqttClientStorage` keeps the queue across restarts of the client in one process, for example in tests. Implement `IResilientMqttClientStorage` for another target. A message counts as queued only after `SaveQueuedMessagesAsync` completed. When the save fails, `EnqueueAsync` throws and the message is not sent.

`MqttApplicationMessage.Payload` is a `ReadOnlySequence<byte>`, which `System.Text.Json` cannot serialize. A custom storage must copy the message to its own type first.

### Failed messages

The client sends queued messages in order. The oldest message stays in the queue until its outcome is known. `ApplicationMessageProcessed` reports each attempt with `IsSuccess`, `PublishResult`, and `Exception`. `ApplicationMessageSkipped` reports each message that left the queue without delivery, with one of these reasons:

| `ApplicationMessageSkipReason` | Cause |
| --- | --- |
| `QueueFull` | The overflow strategy dropped the message. If the message was being sent at that moment, `ApplicationMessageProcessed` still reports the attempt. |
| `Vetoed` | An interceptor rejected the message. |
| `Expired` | The message waited longer than its MQTT 5 message expiry interval. |
| `Undeliverable` | The broker refused the message, the client cannot send it, or the attempts are used up. |

By default the client handles a failed message as follows:

- After a connection problem it repeats a QoS 1 or QoS 2 message. It drops a QoS 0 message that was lost with the connection.
- It repeats a message after the reason codes `UnspecifiedError`, `ImplementationSpecificError`, `PacketIdentifierInUse`, and `QuotaExceeded`.
- It drops the message after any other refusal, when the message is larger than the broker allows, and when the message uses a feature that the protocol version does not have.

The exception of a refusal is `MqttPublishRejectedException`. Attempts without a connection do not count for `WithMaxPublishAttempts`. Set a limit when a broker closes the connection because of certain messages. Without a limit the client sends such a message again and again.

What a lost connection or a restart means for the queued messages:

- QoS 1 and QoS 2 messages stay in the queue until the broker has confirmed them, and they keep their order. A message that was in flight can arrive twice, also with QoS 2 when the broker starts a new session.
- QoS 0 messages can get lost around a reconnect.
- `StopAsync` removes the queue from memory without `ApplicationMessageSkipped` events. The messages in the storage stay there for the next start.

The following examples of this chapter use the `client` of this one:

```csharp
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var factory = new MqttClientFactory();
using var client = ResilientMqttClientFactory.Create(factory.CreateMqttClient(), factory.DefaultLogger);

using var skipped = client.ApplicationMessageSkipped.Subscribe(args =>
    Console.WriteLine($"Dropped {args.ApplicationMessage.Id}: {args.Reason}"));
using var processed = client.ApplicationMessageProcessed.Subscribe(args =>
    Console.WriteLine($"{args.ApplicationMessage.Id}: {args.PublishResult?.ReasonCode} {args.Exception?.Message}"));
using var pending = client.PendingApplicationMessagesCountChanges().Subscribe(count =>
    Console.WriteLine($"{count} messages are pending"));

await client.StartAsync(new ResilientMqttClientOptionsBuilder()
    .WithClientOptions(mqtt => mqtt.WithTcpServer("localhost", 1883))
    .WithPublishRetryDelay(TimeSpan.FromSeconds(2))
    .WithMaxPublishAttempts(5)
    .WithPublishRetryPolicy(result => result.ReasonCode == MqttClientPublishReasonCode.QuotaExceeded)
    .Build());
await client.EnqueueAsync(new MqttApplicationMessageBuilder()
    .WithTopic("telemetry/device-01")
    .WithPayload("42")
    .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
    .Build());
```

An interceptor can change or reject a message immediately before it is sent:

```csharp
using var interceptor = client.InterceptingPublishMessage.Subscribe(args =>
    args.AcceptPublish = args.ApplicationMessage.ApplicationMessage?.Topic.StartsWith("private/", StringComparison.Ordinal) != true);
```

### Reconnect policy

`WithReconnectPolicy` replaces the fixed reconnect delay with a [`MqttReconnectPolicy`](#raw-client-reconnect-helper). `ConnectingFailed` reports the number of the failed attempt and the delay before the next one. The delay is `null` when the policy ends the attempts. The client is then stopped (`IsStarted` is `false`), but it keeps its queue and its subscriptions for the next `StartAsync`.

A connection attempt waits for the answer of the broker up to `MqttClientOptions.Timeout`, which is 100 seconds by default. Set a shorter one with `WithTimeout` for a faster recovery. The builder refuses negative delays, and a delay is never longer than about 24 days.

```csharp
using var failures = client.ConnectingFailed.Subscribe(args =>
    Console.WriteLine($"Attempt {args.Attempt} failed: {args.Exception.Message}. Next attempt in {args.RetryDelay}."));

var options = new ResilientMqttClientOptionsBuilder()
    .WithClientOptions(mqtt => mqtt.WithTcpServer("localhost", 1883))
    .WithReconnectPolicy(MqttReconnectPolicy.Exponential(
        initialDelay: TimeSpan.FromSeconds(1),
        maximumDelay: TimeSpan.FromMinutes(1),
        maxAttempts: 0))
    .Build();
```

### Server redirects

An MQTT 5 broker can ask a client to use another server, in the CONNACK packet or in a DISCONNECT packet. `ServerRedirects()` and `ObserveServerRedirects()` report these requests for `IMqttClient` and `IResilientMqttClient`. `TryGetServerRedirect` reads a redirect from an `MqttClientConnectResult`, an `MqttClientDisconnectedEventArgs`, or an `MqttClientUnexpectedDisconnectReceivedException`.

The resilient client follows a redirect only when its options contain a handler, because the client sends its credentials to the other server. The handler returns the options for the other server, or `null` to stay with the current one. The client uses a temporary redirect for the next attempt, and a permanent one until it is stopped.

```csharp
using var redirects = client.ServerRedirects().Subscribe(redirect =>
    Console.WriteLine($"Use {redirect.ServerReference} (permanent: {redirect.IsPermanent})"));

string[] trustedServers = ["mqtt-1.example.com", "mqtt-2.example.com"];
var redirectOptions = new ResilientMqttClientOptionsBuilder()
    .WithClientOptions(mqtt => mqtt.WithProtocolVersion(MqttProtocolVersion.V500).WithTcpServer("mqtt-1.example.com"))
    .WithServerRedirect((redirect, current) => redirect.ServerReference is { } server && trustedServers.Contains(server)
        ? new MqttClientOptionsBuilder()
            .WithProtocolVersion(MqttProtocolVersion.V500)
            .WithClientId(current.ClientId)
            .WithTcpServer(server)
            .Build()
        : null)
    .Build();
```

### Subscriptions with MQTT 5 properties

`SubscribeAsync` and `UnsubscribeAsync` also accept `MqttClientSubscribeOptions` and `MqttClientUnsubscribeOptions`. The client sends the subscription identifier and the user properties again when a new session starts. `WhereSubscriptionIdentifier` selects the messages of one subscription when topic filters overlap.

```csharp
const uint alarms = 1;
using var alarmMessages = client.ApplicationMessageReceived
    .WhereSubscriptionIdentifier(alarms)
    .Subscribe(args => Console.WriteLine($"Alarm on {args.ApplicationMessage.Topic}"));

await client.SubscribeAsync(new MqttClientSubscribeOptionsBuilder()
    .WithSubscriptionIdentifier(alarms)
    .WithTopicFilter("site/+/alarm", MqttQualityOfServiceLevel.AtLeastOnce)
    .Build());
```

The client repeats a failed SUBSCRIBE or UNSUBSCRIBE until the broker answers. `SynchronizingSubscriptionsFailed` reports each failure and each refused topic filter. The exception of a refused subscription is `MqttSubscriptionRejectedException`.

### Transport operations of the resilient client

These members use the connection directly and bypass the queue. `Publish` and `SendEnhancedAuthenticationExchangeData` fail when the client is not connected.

| Member | Purpose |
| --- | --- |
| `Publish` / `ObservePublish` | Publishes a message and returns the `MqttClientPublishResult` |
| `Connecting` / `ObserveConnecting` | Reports each connection attempt before it starts |
| `InspectPacket` / `ObserveInspectPacket` | Reports the bytes of each packet |
| `SendEnhancedAuthenticationExchangeData` and its `Observe` form | Sends MQTT 5 authentication data |

```csharp
using var publishing = client
    .Publish(message => message.WithTopic("status/device-01").WithPayload("online"))
    .Subscribe(
        result => Console.WriteLine(result.ReasonCode),
        exception => Console.Error.WriteLine(exception.Message));

await client.StopAsync(new MqttClientDisconnectOptionsBuilder()
    .WithReason(MqttClientDisconnectOptionsReason.DisconnectWithWillMessage)
    .WithReasonString("Maintenance")
    .Build());
```

### Direct resilient API and event surfaces

`IResilientMqttClient` implements `IDisposable` and exposes:

- lifecycle/state: `InternalClient`, `IsConnected`, `IsStarted`, `Options`, `PendingApplicationMessagesCount`, `StartAsync`, `StopAsync` with a clean-disconnect flag or `MqttClientDisconnectOptions`, and `PingAsync`;
- queueing: `EnqueueAsync(MqttApplicationMessage)` and `EnqueueAsync(ResilientMqttApplicationMessage)`;
- subscription synchronization: `SubscribeAsync` for topic filters or `MqttClientSubscribeOptions`, and `UnsubscribeAsync` for topics or `MqttClientUnsubscribeOptions`;
- ordinary .NET events, `IObservable<T>` properties, `IObservableAsync<T>` properties, and awaited handler registration methods.

Every direct task operation also has a cold ordinary/async-observable pair: `Enqueue`/`ObserveEnqueue`, `Ping`/`ObservePing`, `Start`/`ObserveStart`, `Stop`/`ObserveStop`, `Subscribe`/`ObserveSubscribe`, and `Unsubscribe`/`ObserveUnsubscribe`. `Start` accepts either `ResilientMqttClientOptions` or an `Action<ResilientMqttClientOptionsBuilder>`; `Stop` accepts an optional clean-disconnect flag or `MqttClientDisconnectOptions`. `Properties()` snapshots `InternalClient`, `IsConnected`, `IsStarted`, `Options`, and `PendingApplicationMessagesCount`, while `Property`/`ObserveProperty` select arbitrary state.

The task operations have overloads with a `CancellationToken`. A canceled `StopAsync` ends only the wait; the client stops nevertheless. Disposing the subscription of `Start`, `Stop`, `Subscribe`, `Unsubscribe`, or `Ping` cancels the operation. A message stays queued when the subscription of `Enqueue` is disposed.

Exceptions of your event handlers are logged and do not stop the client. Every callback of the client can call `StopAsync` or `Dispose`:

- In a callback that the client waits for, `StopAsync` returns when the stop is requested, and the client stops after the callback returned. Start the client again only after that. An earlier `StartAsync` throws an `InvalidOperationException`.
- Do not block a synchronous observer with `StopAsync().Wait()`, because this deadlocks.
- `Dispose` waits for asynchronous handlers that still run.

```csharp
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var factory = new MqttClientFactory();
using var client = ResilientMqttClientFactory.Create(
    factory.CreateMqttClient(),
    factory.DefaultLogger);

using var state = client.PropertySnapshots().Subscribe(snapshot =>
    Console.WriteLine($"Started={snapshot.IsStarted}; queued={snapshot.PendingApplicationMessagesCount}"));

var start = client.Start(options => options.WithClientOptions(mqtt => mqtt
    .WithTcpServer("localhost", 1883)
    .WithClientId("direct-resilient")));

var enqueue = client.Enqueue(new MqttApplicationMessageBuilder()
    .WithTopic("telemetry/device-01")
    .WithPayload("42")
    .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
    .Build());

using var lifetime = start.Subscribe(_ => Console.WriteLine("Resilient client started"));
// Subscribe to enqueue after the start operation completes, or compose both
// operations in the application's pipeline. ObserveStart/ObserveEnqueue provide
// cancellation-aware async-observable equivalents.
```

| Event category | .NET event | `IObservable<T>` | `IObservableAsync<T>` / helper |
| --- | --- | --- | --- |
| message processed | `ApplicationMessageProcessedEvent` | `ApplicationMessageProcessed` | `ApplicationMessageProcessedAsyncObservable` / `ObserveApplicationMessageProcessed()` |
| message received | `ApplicationMessageReceivedEvent` | `ApplicationMessageReceived` | `ApplicationMessageReceivedAsyncObservable` / `ObserveApplicationMessageReceived()` |
| message skipped | `ApplicationMessageSkippedEvent` | `ApplicationMessageSkipped` | `ApplicationMessageSkippedAsyncObservable` / `ObserveApplicationMessageSkipped()` |
| connected | `ConnectedEvent` | `Connected` | `ConnectedAsyncObservable` / `ObserveConnected()` |
| connecting failed | `ConnectingFailedEvent` | `ConnectingFailed` | `ConnectingFailedAsyncObservable` / `ObserveConnectingFailed()` |
| state changed | `ConnectionStateChangedEvent` | `ConnectionStateChanged` | `ConnectionStateChangedAsyncObservable` / `ObserveConnectionStateChanged()` |
| disconnected | `DisconnectedEvent` | `Disconnected` | `DisconnectedAsyncObservable` / `ObserveDisconnected()` |
| synchronization failed | `SynchronizingSubscriptionsFailedEvent` | `SynchronizingSubscriptionsFailed` | `SynchronizingSubscriptionsFailedAsyncObservable` / `ObserveSynchronizingSubscriptionsFailed()` |
| subscriptions changed | `SubscriptionsChangedEvent` | `SubscriptionsChanged()` | `ObserveSubscriptionsChanged()` |
| publish interception | `InterceptingPublishMessageEvent` | `InterceptingPublishMessage` | `InterceptingPublishMessageAsyncObservable` / `ObserveInterceptingPublishMessage()` |
| pending count changed | `PendingApplicationMessagesCountChangedEvent` | `PendingApplicationMessagesCountChanges()` | `ObservePendingApplicationMessagesCount()` |

Each `Register...Handler` method accepts `Func<TEventArgs, CancellationToken, ValueTask>` and returns an `IDisposable` registration. All events except the pending count have one.

The supporting public models are:

- `ResilientMqttApplicationMessage`: queue `Id`, `ApplicationMessage`, and the time `EnqueuedAt`;
- `ApplicationMessageProcessedEventArgs`: message, optional `PublishResult` and exception, and `IsSuccess`;
- `ApplicationMessageSkippedEventArgs`: skipped message and its `ApplicationMessageSkipReason`;
- `ConnectingFailedEventArgs`: optional connect result, exception, number of the attempt, and delay before the next one;
- `InterceptingPublishMessageEventArgs`: message and mutable `AcceptPublish` flag;
- `ResilientProcessFailedEventArgs`: exception plus added/removed topic filters;
- `MqttPublishRejectedException`, `MqttSubscriptionRejectedException`, and `MqttClientConnectRejectedException`: refusals of the broker;
- `SubscriptionsChangedEventArgs`: subscribe and unsubscribe results;
- `MqttPendingMessagesOverflowStrategy`: `DropOldestQueuedMessage` or `DropNewMessage`;
- `ReconnectionResult`: `StillConnected`, `Reconnected`, `Recovered`, or `NotConnected`.

## Payloads, JSON, and topics

### Payload access

`Payload()` returns the MQTTnet `ReadOnlySequence<byte>` without forcing a new array. `PayloadUtf8()` decodes one event. `ToUtf8String()` projects an entire message sequence.

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var source = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .SubscribeToTopic("data/#");

using var raw = source.Subscribe(message =>
{
    var payload = message.Payload();
    Console.WriteLine($"{payload.Length} bytes: {message.PayloadUtf8()}");
});

using var text = source.ToUtf8String().Subscribe(Console.WriteLine);
```

### JSON dictionaries and typed models

The library uses `System.Text.Json`; no Newtonsoft.Json dependency is required.

```csharp
using System.Text.Json;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var source = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .SubscribeToTopic("sensors/+/reading");

using var dictionaries = source
    .ToDictionary()
    .Subscribe(values =>
    {
        if (values is not null)
        {
            Console.WriteLine(values["temperature"]);
        }
    });

using var temperatures = source
    .ToDictionary()
    .Where(values => values is not null)
    .Select(values => values!.ToDictionary(
        static pair => pair.Key,
        static pair => pair.Value!))
    .Observe("temperature")
    .ToDouble()
    .Subscribe(value => Console.WriteLine($"{value:F1} °C"));

using var readings = source
    .ToObject(static json => JsonSerializer.Deserialize<SensorReading>(json))
    .Subscribe(reading => Console.WriteLine(reading));

public sealed record SensorReading(
    string SensorId,
    double Temperature,
    DateTimeOffset Timestamp);
```

`ToObject<T>` also accepts `JsonTypeInfo<T>` for source-generated serialization. An empty payload or invalid JSON gives `null` from `ToDictionary` and the default value from `ToObject`. Other exceptions of your converter end the pipeline with an error.

`Observe` emits the values of one key. Its observers share one source subscription, and a new observer first receives the most recent value. The explicit normalization above bridges the nullable `ToDictionary` result to `Observe`'s non-null dictionary receiver.

The conversion family is `ToBool`, `ToByte`, `ToInt16`, `ToInt32`, `ToInt64`, `ToSingle`, `ToDouble`, and `ToString`. A value that cannot be converted ends the pipeline with an error.

### Topic filtering and extraction

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var all = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .SubscribeToTopic("#");

using var selected = all
    .WhereTopicMatchesAny("sensors/+/temperature", "alarms/#")
    .WhereTopicIsNotMatch("alarms/debug/#")
    .WhereTopicLevelCount(3)
    .Subscribe(message => Console.WriteLine(message.ApplicationMessage.Topic));

using var values = all
    .ExtractTopicValues("sites/{site}/devices/{device}/status")
    .Subscribe(item =>
    {
        Console.WriteLine($"Site={item.Values["site"]}; device={item.Values["device"]}");
        Console.WriteLine(item.Message.PayloadUtf8());
    });

using var deviceIds = all
    .SelectTopicLevel(2)
    .Subscribe(Console.WriteLine);

using var groups = all
    .GroupByTopicLevel(1)
    .Subscribe(group =>
    {
        Console.WriteLine($"New group: {group.Key}");
        group.Subscribe(message => Console.WriteLine(message.PayloadUtf8()));
    });
```

`WhereTopicIsMatch` is available with the subscribe/JSON helpers. `TopicFilterExtensions` adds `WhereTopicMatchesAny`, `WhereTopicIsNotMatch`, `ExtractTopicValues`, `WhereTopicLevelCount`, `SelectTopicLevel`, `GroupByTopic`, and `GroupByTopicLevel`. Async-observable equivalents return `IObservableAsync<T>`.

An empty `WhereTopicMatchesAny()` filter list produces an empty sequence. `SelectTopicLevel` ignores messages without the requested zero-based level. Topic patterns use MQTT wildcard matching; extraction patterns use `{name}` placeholders.

`WhereTopicIsMatch`, `ToDictionary`, and `Observe` of ordinary observables subscribe to their source again with a growing delay after an error. The other operators pass the error on.

Topic groups do not end with the subscription to `GroupByTopic` or `GroupByTopicLevel`. Dispose the subscription of each group yourself.

## Connection configuration and Last Will

### Connection, session, and credentials

```csharp
using MQTTnet.Rx.Client;

var clients = Create.MqttClient()
    .WithClientOptions(options => options
        .WithTcpServer("broker.example.com", 1883)
        .WithUserCredentials("device-01", "secret")
        .WithSessionOptions(cleanStart: false, sessionExpiryInterval: 3_600)
        .WithConnectionSettings(
            keepAlivePeriod: TimeSpan.FromSeconds(30),
            timeout: TimeSpan.FromSeconds(10)));
```

`WithUserCredentials` accepts string or byte-array passwords, or a callback. The callback runs for each connection attempt, also for reconnects, so that you can renew a token. It must return quickly: keep the token in memory and renew it in the background.

```csharp
using System.Text;
using MQTTnet.Rx.Client;

var currentToken = "initial-token";

var clients = Create.MqttClient()
    .WithClientOptions(options => options
        .WithTcpServer("broker.example.com", 8883)
        .WithTlsEnabled()
        .WithUserCredentials(_ => ("device-01", Encoding.UTF8.GetBytes(currentToken))))
    .WithAutoReconnect(MqttReconnectPolicy.Exponential(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), 0));
```

Two options that the MQTTnet builder does not offer are extensions of the finished `MqttClientOptions`:

```csharp
using MQTTnet;
using MQTTnet.Rx.Client;

var options = new MqttClientOptionsBuilder()
    .WithTcpServer("localhost", 1883)
    .Build()
    .WithFeatureValidation(false)
    .WithWriterBuffer(initialSize: 8192, maximumSize: 131072);
```

`WithFeatureValidation(false)` lets a client use MQTT 5 settings with an older protocol version, which ignores them. `WithWriterBuffer` sets the start size of the packet buffer and the size above which it is released after use.

### WebSocket

`WithWebSocketUri` configures the WebSocket transport. The second parameter changes headers, sub-protocols, proxy, cookies, and other settings:

```csharp
using MQTTnet.Rx.Client;

var token = Environment.GetEnvironmentVariable("BROKER_TOKEN");
var clients = Create.MqttClient()
    .WithClientOptions(options => options
        .WithWebSocketUri(
            "wss://broker.example.com/mqtt",
            socket => socket
                .WithRequestHeaders(new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" })
                .WithSubProtocols(["mqtt"]))
        .WithTlsEnabled());
```

### Azure and AWS

```csharp
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Client;

var azure = Create.MqttClient()
    .WithClientOptions(options => options.ForAzureIotHub("my-hub.azure-devices.net", "device-1", CreateSasToken))
    .WithAutoReconnect(MqttReconnectPolicy.Exponential(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), 0));

using var certificate = X509CertificateLoader.LoadPkcs12FromFile("device.pfx", Environment.GetEnvironmentVariable("DEVICE_PFX_PASSWORD"));
var aws = Create.MqttClient()
    .WithClientOptions(options => options.ForAwsIotCore(
        "example-ats.iot.eu-central-1.amazonaws.com",
        "device-1",
        certificate,
        useAlpn443: true));

static string CreateSasToken() => Environment.GetEnvironmentVariable("IOT_HUB_SAS") ?? string.Empty;
```

| Helper | Configures |
| --- | --- |
| `ForAzureIotHub` | Host name, device ID, and a SAS token or a callback that creates the token for each connection attempt |
| `ForAzureEventGrid` | Host name, client ID, authentication name, and an X.509 certificate |
| `ForAwsIotCore` | Endpoint, client ID, and an X.509 certificate. It uses port 8883, or port 443 with the ALPN protocol of AWS when `useAlpn443` is `true`. |

### TLS

All TLS helpers of one `MqttClientOptionsBuilder` add to the same settings, in any order.

```csharp
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Client;

using var clientCertificate = X509CertificateLoader.LoadPkcs12FromFile("device.pfx", Environment.GetEnvironmentVariable("DEVICE_PFX_PASSWORD"));
using var authority = X509CertificateLoader.LoadCertificateFromFile("plant-ca.crt");

var clients = Create.MqttClient()
    .WithClientOptions(options => options
        .WithTcpServer("broker.plant.example", 8883)
        .WithTlsProtocols(SslProtocols.Tls12 | SslProtocols.Tls13)
        .WithTlsTargetHost("broker.plant.example")
        .WithTlsTrustChain([authority])
        .WithTlsRevocationMode(X509RevocationMode.NoCheck)
        .WithTlsClientCertificate(clientCertificate));
```

| Helper | Effect |
| --- | --- |
| `WithTlsEnabled()` | Uses TLS with the default settings |
| `WithTlsProtocols(protocols)` | Limits the TLS versions |
| `WithTlsTargetHost(name)` | Sets the name that the server certificate must match |
| `WithTlsTrustChain(certificates)` | Trusts only certificates that lead to one of these authorities |
| `WithTlsRevocationMode(mode)` | Sets how revoked certificates are detected |
| `WithTlsCertificateValidation(handler)` | Decides about the server certificate, for example `context => context.SslPolicyErrors == 0` |
| `WithTlsClientCertificate(certificate)`, `WithTlsClientCertificates(certificates)` | Sends client certificates |
| `WithTlsClientCertificatesProvider(provider)` | Gets the client certificates for each connection, for example after a renewal |
| `WithTlsCertificateSelection(handler)` | Selects the client certificate during the handshake |
| `WithTlsApplicationProtocols(protocols)` | Offers ALPN protocols |
| `WithTls(configure)` | Changes any other setting of `MqttClientTlsOptionsBuilder` |
| `WithTlsTrustAllCertificates()` | Disables certificate validation. Use it only in controlled development environments. |

MQTTnet's own `WithTlsOptions` replaces these settings until the next helper is called.

### Enhanced authentication

MQTT 5 enhanced authentication exchanges AUTH packets while the client connects. `WithEnhancedAuthentication` sets the method, the first data, and a delegate that answers the broker, so you need no handler class.

```csharp
using System.Security.Cryptography;
using System.Text;
using MQTTnet;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var key = Encoding.UTF8.GetBytes(Environment.GetEnvironmentVariable("MQTT_KEY")
    ?? throw new InvalidOperationException("Set MQTT_KEY."));

using var client = new MqttClientFactory().CreateMqttClient();

using var connection = client
    .Connect(new MqttClientOptionsBuilder()
        .WithTcpServer("localhost", 1883)
        .WithEnhancedAuthentication("HMAC-SHA256", null, async (challenge, cancellationToken) =>
        {
            var response = HMACSHA256.HashData(key, challenge.AuthenticationData);
            await challenge.SendAsync(
                new SendMqttEnhancedAuthenticationDataOptions { Data = response },
                cancellationToken);
        })
        .Build())
    .Subscribe(
        result => Console.WriteLine(result.ResultCode),
        error => Console.Error.WriteLine(error.Message));

Console.ReadLine();
```

`client.Reauthenticate(data)` starts the exchange again on an open connection. Inside a handler, `Send`, `Receive`, `ObserveSend`, and `ObserveReceive` offer the exchange as observables. See [Enhanced authentication of the server](#enhanced-authentication-of-the-server) for the other side.

### Last Will and Testament

`WithLastWill(message)` copies a complete application message, including the content type, response topic, correlation data, expiry, payload format, and user properties. A second overload adds a delay.

```csharp
using System.Text.Json.Serialization;
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;

var offline = new MqttApplicationMessageBuilder()
    .WithTopic("clients/pump1/status")
    .WithPayload("offline")
    .WithContentType("text/plain")
    .WithPayloadFormatIndicator(MqttPayloadFormatIndicator.CharacterData)
    .WithRetainFlag()
    .Build();

var plain = Create.MqttClient()
    .WithClientOptions(options => options
        .WithTcpServer("localhost", 1883)
        .WithClientId("pump1")
        .WithSessionExpiryInterval(300)
        .WithLastWill(offline, TimeSpan.FromSeconds(30)));

var json = Create.MqttClient()
    .WithClientOptions(options => options
        .WithTcpServer("localhost", 1883)
        .WithClientId("pump2")
        .WithLastWillJson("clients/pump2/status", new PumpStatus("offline"), PumpJsonContext.Default.PumpStatus)
        .WithLastWillExpiry(TimeSpan.FromHours(1)));

internal sealed record PumpStatus(string State);

[JsonSerializable(typeof(PumpStatus))]
internal sealed partial class PumpJsonContext : JsonSerializerContext;
```

The Last Will family covers:

- `WithLastWill` for a complete message, or for string or byte payloads with QoS and retain;
- `WithLastWillJson<T>` with `JsonTypeInfo<T>`, or with reflection-based JSON and optional `JsonSerializerOptions`;
- `WithPresenceLastWill` and `WithPresenceLastWillJson` convenience payloads;
- `WithDelayedLastWill` using an MQTT 5 will-delay interval;
- `WithLastWillMetadata` for content type and correlation data;
- `WithLastWillExpiry`, `WithLastWillResponseTopic`, and `WithLastWillPayloadFormat` for single properties;
- `WithLastWillUserProperties` for string, `ArraySegment<byte>`, or `ReadOnlyMemory<byte>` dictionaries.

The broker publishes a delayed Last Will at the latest when the session ends, so also set a session expiry interval. Message properties and delays need MQTT 5.

### Raw-client reconnect helper

`WithAutoReconnect` watches each connected client and connects it again with its own options after a disconnection. The sequence emits a client when it is first connected and after each recovery. Disposal cancels pending attempts.

`WithAutoReconnect()` waits 5 seconds between unlimited attempts. Pass a delay and a maximum, or a `MqttReconnectPolicy`, to choose the delays, the number of attempts, and the failures that are worth another attempt.

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var policy = MqttReconnectPolicy.Exponential(
    initialDelay: TimeSpan.FromSeconds(1),
    maximumDelay: TimeSpan.FromMinutes(1),
    maxAttempts: 0);

using var connection = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .WithAutoReconnect(policy)
    .Subscribe(
        client => Console.WriteLine($"Connected: {client.IsConnected}"),
        error => Console.Error.WriteLine($"Gave up: {error.Message}"));
```

| Policy | Delay | Another attempt after |
| --- | --- | --- |
| `MqttReconnectPolicy.Fixed(delay, maxAttempts)` | Always the same | Every failure |
| `MqttReconnectPolicy.Exponential(initial, maximum, maxAttempts)` | Doubles up to the maximum, with up to 20 % random reduction | Every failure except a permanent refusal, such as `NotAuthorized` or `ClientIdentifierNotValid` |

`maxAttempts` counts the failed attempts of one recovery; `0` means no limit. When the policy allows no other attempt, the sequence ends with the last error. `ShouldRetry` replaces the rule for the failures:

```csharp
using MQTTnet;
using MQTTnet.Rx.Client;

var policy = MqttReconnectPolicy.Fixed(TimeSpan.FromSeconds(5), 10) with
{
    ShouldRetry = static context => context.ResultCode != MqttClientConnectResultCode.Banned,
};

var clients = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .WithAutoReconnect(policy, TimeProvider.System);
```

The `TimeProvider` overload makes the delays testable. The same overloads exist for `IObservableAsync<IMqttClient>` and preserve cancellation through reconnect delays and attempts:

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives.Async;

using var cancellation = new CancellationTokenSource();
var clients = Create.MqttClientSignal()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .WithAutoReconnect(TimeSpan.FromSeconds(5), maxReconnectAttempts: 10);

await using var lifetime = await clients.SubscribeAsync(
    (client, _) =>
    {
        Console.WriteLine($"Connected={client.IsConnected}");
        return ValueTask.CompletedTask;
    },
    cancellation.Token);
```

Limits:

- The sequence emits its client again after each reconnect, so operations such as `clients.Publish(message)` or `clients.Request(...)` run again. Use `clients.Take(1).Publish(message)` for a single run, and keep the client connected with another subscription of `clients`. `PingPeriodically` and `ConnectionStatus` use each client only once.
- The helper does not repeat a failed first connection. `WithClientOptions` reports that failure, and the sequence ends.
- It does not add an outbound queue. Use the [resilient client](#resilient-client) when the broker can be away at the start or when messages must be queued.

## Low-allocation APIs

Import `MQTTnet.Rx.Client.MemoryEfficient` (or the `.Reactive.MemoryEfficient` namespace). The same family exists for `IObservable<T>` and `IObservableAsync<T>`.

### Pooled payloads

```csharp
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Client.MemoryEfficient;
using ReactiveUI.Primitives;

var source = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .SubscribeToTopic("binary/#");

using var pooled = source.ToPooledPayload().Subscribe(item =>
{
    try
    {
        Process(item.Buffer.AsSpan(0, item.Length));
    }
    finally
    {
        item.ReturnBuffer(); // Required exactly once.
    }
});

static void Process(ReadOnlySpan<byte> payload) =>
    Console.WriteLine($"Received {payload.Length} bytes");
```

Do not retain the buffer after calling `ReturnBuffer`. Use `ToPayloadArray` when data must outlive the callback. `GetPayloadLength` avoids copying, and `ToUtf8StringLowAlloc(maxStackSize)` uses stack decoding for suitably small payloads.

### Batching, rate control, filtering, and back-pressure

```csharp
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Client.MemoryEfficient;
using ReactiveUI.Primitives;

var source = Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .SubscribeToTopic("telemetry/#")
    .WhereTopicStartsWith("telemetry/line-")
    .WhereTopicEndsWith("/value");

using var batches = source
    .BatchProcess(
        count: 100,
        batch => batch.Sum(message => message.ApplicationMessage.Payload.Length))
    .Subscribe(totalBytes => Console.WriteLine($"Batch bytes: {totalBytes}"));

using var sampled = source
    .SampleMessages(TimeSpan.FromSeconds(1))
    .ObserveOnThreadPool()
    .Subscribe(message => Console.WriteLine(message.ApplicationMessage.Topic));

using var dropped = source
    .WithBackPressureDrop(message =>
        Console.Error.WriteLine($"Dropped {message.ApplicationMessage.Topic}"))
    .Subscribe(ProcessSlowly);

using var queued = source
    .WithBackPressureQueue(
        maxQueueSize: 500,
        onOverflow: message =>
            Console.Error.WriteLine($"Queue full: {message.ApplicationMessage.Topic}"))
    .Subscribe(ProcessSlowly);

static void ProcessSlowly(MQTTnet.MqttApplicationMessageReceivedEventArgs message) =>
    Console.WriteLine(message.ApplicationMessage.Topic);
```

`BatchProcess` batches by time (optionally with a scheduler/sequencer) or by count. `ThrottleMessages`, `SampleMessages`, `GroupByTopic`, `WhereTopicStartsWith`, `WhereTopicEndsWith`, and `ObserveOnThreadPool` cover the other common high-throughput shapes.

`WithBackPressureDrop` drops a message while the observer handles another one. `WithBackPressureQueue` keeps a limited number of messages and drops a new message when the queue is full. Both invoke the optional callback for each dropped message. Keep callbacks fast.

### Buffer utilities

- `BufferPool.DefaultBufferSize`, `Rent`, `Return`, `RentScope`, `ToArray`, and `CopyToRented` expose the shared `ArrayPool<byte>` policy.
- `BufferScope` rents in its constructors, exposes `Buffer`, `Span`, and `Memory`, and returns the array on `Dispose`.
- `SpanParser<T>` is the public `ReadOnlySpan<byte>` parsing delegate used by allocation-sensitive consumers.

```csharp
using MQTTnet.Rx.Client.MemoryEfficient;

using var buffer = BufferPool.RentScope(4_096);
Span<byte> writable = buffer.Span;
writable[0] = 0x2A;
```

## Diagnostics

### Inspect packets

MQTTnet starts to inspect packets when a client connects. Attach the inspection before the connection to see the CONNECT and CONNACK packets:

```csharp
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

using var connection = Create.MqttClient()
    .WithPacketInspection(packet => Console.WriteLine($"{packet.Direction}: {packet.Buffer.Length} bytes"))
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883))
    .Subscribe(client => Console.WriteLine($"Connected: {client.IsConnected}"));
```

`WithPacketInspection` also accepts an `IObserver<InspectMqttPacketEventArgs>` and works with resilient clients and async-observable sequences. `InspectPacket()` observes a client that you already have. Its first subscription on a connected client starts with the next connection of this client. Packets wait in memory while the observer is busy, so keep these observers fast.

### Packet traces

`TracePackets()` decodes every packet that a client sends and receives into the packet types of MQTTnet. Each `MqttPacketTrace` has the timestamp, direction, packet type, packet identifier, length, decoded packet, and raw bytes. A damaged packet does not end the sequence; its trace has a `DecodeError` instead of a packet.

```csharp
using MQTTnet;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

using var client = new MqttClientFactory().CreateMqttClient();

using var log = client.TracePackets().Subscribe(trace => Console.WriteLine(trace));

using var acknowledgements = client
    .TracePackets(new MqttPacketTraceOptions { RedactCredentials = true })
    .WherePacketType(MqttControlPacketType.PubAck)
    .Subscribe(trace => Console.WriteLine(
        $"{trace.PacketIdentifier}: {(trace.Packet as MqttPubAckPacket)?.ReasonCode}"));

await client.ConnectAsync(new MqttClientOptionsBuilder()
    .WithTcpServer("localhost", 1883)
    .WithCredentials("operator", "secret")
    .Build());
await client.PublishStringAsync("plant/line1/state", "running", MqttQualityOfServiceLevel.AtLeastOnce);

Console.ReadLine();
```

- `ToString()` and `Describe()` print `***` in place of user names, passwords, and authentication data. `Describe(true)` prints them. The decoded packet and the raw bytes still contain the credentials unless you set `MqttPacketTraceOptions.RedactCredentials`. Set it before you store or forward traces.
- Subscribe before the client connects, as with every packet inspection.
- `DecodePackets()` and `ToPacketTrace()` decode packets that you already inspect. The decoder reads the protocol version from the CONNECT packet. Pass the version when the inspection starts later, for example `client.InspectPacket().DecodePackets(MqttProtocolVersion.V311)`.
- `ObserveTracePackets()` is the async-observable form.

### MQTTnet log messages

`LogMessages()` turns an `MqttNetEventLogger` into a sequence. Pass the logger to `Create.MqttClient(logger)` or `Create.ResilientMqttClient(logger)`. MQTTnet writes log messages only while somebody observes them. `ObserveLogMessages()` is the async-observable form.

```csharp
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

var logger = new MqttNetEventLogger("plant-client");

using var log = logger.LogMessages(MqttNetLogLevel.Info).Subscribe(message =>
    Console.WriteLine($"{message.Timestamp:O} [{message.Level}] {message.Source}: {message.Message} {message.Exception?.Message}"));

using var client = Create.ResilientMqttClient(logger)
    .WithResilientClientOptions(options => options
        .WithClientOptions(clientOptions => clientOptions.WithTcpServer("localhost", 1883)))
    .Subscribe(_ => Console.WriteLine("Started"));

Console.ReadLine();
```

### Message snapshots and topic checks

These helpers describe a message for a log, a user interface, or a test. They work with every `MqttApplicationMessage`, also in server event handlers.

- `ToReceivedMqttMessage` copies a message with its payload and MQTT metadata into a `ReceivedMqttMessage`, which stays valid after the callback.
- `PayloadInspector` detects JSON, finite numbers, boolean values, text, and binary data.
- `MqttPayloadEncoding` converts text, JSON, numbers, hexadecimal, and Base64 input to payload bytes and checks the input.
- `TopicDiagnostics.Find` reports invalid topics and payloads. With `IncludeConventions` it also reports valid topics that break common naming conventions: whitespace, a leading slash, and empty levels.

```csharp
using MQTTnet;
using MQTTnet.Rx.Client;

var snapshot = new MqttApplicationMessageBuilder()
    .WithTopic("/plant//line 1")
    .WithPayload(MqttPayloadEncoding.BuildBytes("{\"pressure\":42}", PayloadFormat.Json))
    .Build()
    .ToReceivedMqttMessage("Broker ingress", TimeProvider.System);

var options = new TopicDiagnosticsOptions { IncludeConventions = true };
foreach (var issue in TopicDiagnostics.Find(snapshot, options))
{
    Console.WriteLine($"{issue.Kind}: {issue.Detail}");
}
```

## MQTT server

`MQTTnet.Rx.Server` creates a shared in-process MQTTnet broker and exposes the complete MQTTnet server-event surface as synchronous and asynchronous observables.

### Start a broker and observe events

```csharp
using MQTTnet.Rx.Server;
using ReactiveUI.Primitives;

var servers = Create.MqttServer(builder => builder
    .WithDefaultEndpoint()
    .WithDefaultEndpointPort(1883)
    .Build());

using var broker = servers.Subscribe(session =>
{
    session.Disposable.Add(session.Server.ClientConnected().Subscribe(
        value => Console.WriteLine($"Connected: {value.ClientId}")));

    session.Disposable.Add(session.Server.ClientDisconnected().Subscribe(
        value => Console.WriteLine($"Disconnected: {value.ClientId}")));

    session.Disposable.Add(session.Server.InterceptingPublish().Subscribe(
        value => Console.WriteLine($"Publish: {value.ApplicationMessage.Topic}")));
});
```

`Create.MqttServerSignal` is the async-observable factory. Both factories retry server startup up to three times. One factory sequence shares one server between its subscribers and stops it after the final `MqttServerSession` is disposed.

`MqttServerSession` exposes `Server`, `IsDisposed`, `Add(IDisposable)`, `Dispose`, and `DisposeAsync`. It has no public constructor; consume the instance emitted by the factory.

Know these properties of the MQTTnet broker:

- Synchronous event observers run inside the broker. If one throws, MQTTnet logs the exception and skips the handlers of this event that were attached later. Handle exceptions in the observer, or use the `Observe...` forms.
- The broker releases sessions by client identifier. A client that connects again with the same identifier directly after a disconnect can lose the new connection, so it should be ready to reconnect.
- `WithLoopbackEndpoint(port)` and the `Create` factories check whether an IPv6 address can be used, so the broker also starts on a computer where IPv6 is turned off.

### Prepare the server before it starts

`MqttServerLifetimeOptions` configures a server that a factory owns. Handlers that you attach in `ConfigureBeforeStart` see the first client. The returned resource is disposed after the server stopped.

| Property | Purpose |
| --- | --- |
| `ConfigureBeforeStart` | Attaches handlers before the server listens |
| `StopOptions` | Disconnect reason and other options for the stop |
| `RetainedMessageStore` | Keeps retained messages between two runs |
| `Logger` | Receives the MQTTnet log messages |
| `Adapters` | Replaces the server adapters, for example for another transport |

```csharp
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Server;
using MQTTnet.Server;
using ReactiveUI.Primitives;

var options = new MqttServerLifetimeOptions
{
    ConfigureBeforeStart = static server => server.ValidatingConnection().Subscribe(static connection =>
    {
        if (connection.UserName != "operator")
        {
            connection.Reject(MqttConnectReasonCode.BadUserNameOrPassword, "Unknown user.");
        }
    }),
    RetainedMessageStore = new FileMqttRetainedMessageStore(
        Path.Combine(AppContext.BaseDirectory, "mqtt-state", "RetainedMessages.json")),
    StopOptions = new MqttServerStopOptions
    {
        DefaultClientDisconnectOptions = new MqttServerClientDisconnectOptions
        {
            ReasonCode = MqttDisconnectReasonCode.ServerShuttingDown,
        },
    },
};

var servers = Create.MqttServer(
    static builder => builder.WithDefaultEndpoint().WithDefaultEndpointPort(1883).Build(),
    options);

using var broker = servers.Subscribe(static session =>
    Console.WriteLine($"Started: {session.Server.IsStarted}"));
Console.ReadLine();
```

`Create.MqttServerSignal(builder, options)` is the asynchronous form.

### Persistent retained messages

`MqttServerWithRetainedMessages` and `MqttServerWithRetainedMessagesSignal` save every change of the retained messages in `RetainedMessages.json` and restore them on the next start. Pass a directory to control the storage location; omitting it uses the system temporary directory.

```csharp
using MQTTnet.Rx.Server;
using ReactiveUI.Primitives;

var servers = Create.MqttServerWithRetainedMessages(
    builder => builder
        .WithDefaultEndpoint()
        .WithDefaultEndpointPort(1883)
        .Build(),
    retainedMessageDirectory: Path.Combine(AppContext.BaseDirectory, "mqtt-state"));

using var broker = servers.Subscribe(session =>
{
    session.Disposable.Add(session.Server.RetainedMessageChanged().Subscribe(
        value => Console.WriteLine(value.ChangedRetainedMessage.Topic)));
    session.Disposable.Add(session.Server.RetainedMessagesCleared().Subscribe(
        _ => Console.WriteLine("Retained messages cleared")));
});
```

Both factories use a `FileMqttRetainedMessageStore`. It always saves the current messages of the broker, after every change and when the broker stops. It replaces the file in one step, so an interrupted save does not damage it. It keeps user properties and expiry intervals. A file that is not valid is renamed to `*.unreadable`, and the server starts without messages. A failed save is logged and repeated with the next change or at the stop.

Implement `IMqttRetainedMessageStore` to keep the messages somewhere else, and set it in `MqttServerLifetimeOptions.RetainedMessageStore`:

```csharp
using MQTTnet;
using MQTTnet.Rx.Server;

var store = new MemoryRetainedMessageStore();
var options = new MqttServerLifetimeOptions { RetainedMessageStore = store };

internal sealed class MemoryRetainedMessageStore : IMqttRetainedMessageStore
{
    private IReadOnlyList<MqttApplicationMessage> _messages = [];

    public ValueTask<IReadOnlyList<MqttApplicationMessage>> LoadAsync(CancellationToken cancellationToken) =>
        ValueTask.FromResult(_messages);

    public ValueTask SaveAsync(IReadOnlyList<MqttApplicationMessage> messages, CancellationToken cancellationToken)
    {
        _messages = messages;
        return ValueTask.CompletedTask;
    }
}
```

`IMqttRetainedMessageModel` and `MqttRetainedMessageModel` round-trip MQTT retained messages. Their public contract includes `Topic`, `Payload`, `QualityOfServiceLevel`, `ContentType`, `ResponseTopic`, `CorrelationData`, `PayloadFormatIndicator`, and `UserProperties`, plus `Create(MqttApplicationMessage)` and `ToApplicationMessage()`. `MqttRetainedMessageModel` also has `MessageExpiryInterval`.

### TLS, client certificates, and transport options

`MqttServerCertificateProvider` supplies the server certificate. `Update` changes it while the server runs: new connections use the new certificate and open connections continue. The caller owns and disposes the certificates.

```csharp
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using MQTTnet.Rx.Server;
using MQTTnet.Server;
using ReactiveUI.Primitives;

using var certificate = X509CertificateLoader.LoadPkcs12FromFile("broker.pfx", Environment.GetEnvironmentVariable("BROKER_PFX_PASSWORD"));
using var authority = X509CertificateLoader.LoadCertificateFromFile("clients-ca.cer");
var certificates = new MqttServerCertificateProvider(certificate);

using var broker = Create.MqttServer(builder => builder
    .WithoutDefaultEndpoint()
    .WithEncryptedEndpoint()
    .WithEncryptedEndpointPort(8883)
    .WithEncryptionCertificate(certificates)
    .WithClientCertificate((_, clientCertificate, _, _) =>
    {
        if (clientCertificate is null)
        {
            return false;
        }

        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(authority);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        return chain.Build(X509CertificateLoader.LoadCertificate(clientCertificate.GetRawCertData()));
    })
    .WithKeepAliveMonitorInterval(TimeSpan.FromSeconds(1))
    .WithWriterBuffer(initialSize: 4_096, maximumSize: 65_536)
    .WithNoDelay(true)
    .WithLinger(new LingerOption(true, 0))
    .Build()).Subscribe();

// Later: new connections use the renewed certificate, open connections continue.
using var renewed = X509CertificateLoader.LoadPkcs12FromFile("broker-renewed.pfx", Environment.GetEnvironmentVariable("BROKER_PFX_PASSWORD"));
certificates.Update(renewed);
```

`WithCipherSuites` limits the TLS cipher suites. The platform does not support it on Windows and Android.

### Watch the state of the server

| Method | Emits |
| --- | --- |
| `ClientsChanges` / `ObserveClientsChanges` | The connected clients at once and after every connection change |
| `SubscriptionsChanges` / `ObserveSubscriptionsChanges` | The topic filters by client identifier after every change |
| `Statistics` / `ObserveStatistics` | `MqttServerStatistics` at once and after every interval |

MQTTnet cannot list its subscriptions, so `SubscriptionsChanges` knows only those made after it was subscribed. Attach it in `ConfigureBeforeStart` to see all of them. A subscription stays in the list when the server refuses to remove it. The server never waits for these observers. Changes that arrive while an observer is busy are combined, and the observer always gets the newest state.

```csharp
using MQTTnet.Rx.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

var options = new MqttServerLifetimeOptions
{
    ConfigureBeforeStart = static server => new MultipleDisposable(
        server.ClientsChanges().Subscribe(static clients =>
            Console.WriteLine($"Connected clients: {clients.Count}")),
        server.SubscriptionsChanges().Subscribe(static subscriptions =>
        {
            foreach (var (clientId, filters) in subscriptions)
            {
                Console.WriteLine($"{clientId}: {filters.Count} topic filters");
            }
        }),
        server.Statistics(TimeSpan.FromSeconds(10)).Subscribe(static load => Console.WriteLine(load))),
};

using var broker = Create.MqttServer(static builder => builder.WithDefaultEndpoint().Build(), options).Subscribe();
Console.ReadLine();
```

In `MqttClientStatusProperties`, the byte counts are from the view of the server, but the packet and message counts are from the view of the client. `MqttServerStatistics` always uses the view of the server.

### Publish from the server and control clients

`InjectApplicationMessages` publishes a sequence of messages. The short operations need no options object.

```csharp
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Rx.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

using var broker = Create.MqttServer(static builder => builder.WithDefaultEndpoint().Build()).Subscribe(static session =>
{
    var server = session.Server;
    var readings = Signal.Every(TimeSpan.FromSeconds(5)).Select(static count => new MqttApplicationMessageBuilder()
        .WithTopic("broker/uptime")
        .WithPayload(count.ToString())
        .Build());

    session.Disposable.Add(server.InjectApplicationMessages(readings).Subscribe());
    session.Disposable.Add(server
        .InjectApplicationMessageOperation("broker/state", "online", MqttQualityOfServiceLevel.AtLeastOnce, true)
        .Subscribe());
    session.Disposable.Add(server.ClientConnected().Subscribe(client =>
        server.SubscribeClient(client.ClientId, $"commands/{client.ClientId}").Subscribe()));
    session.Disposable.Add(server.ClientSubscribedTopic().Subscribe(subscription =>
    {
        if (subscription.TopicFilter.Topic == "#")
        {
            server.DisconnectClient(subscription.ClientId, MqttDisconnectReasonCode.AdministrativeAction).Subscribe();
        }
    }));
});
Console.ReadLine();
```

### Capabilities, expiry, and rejections

- `AdvertiseCapabilities` tells MQTT 5 clients the limits of the server in the connection acknowledgement. MQTTnet does not enforce these limits.
- `EnforceExpiry` removes expired sessions and expired retained messages, which MQTTnet keeps forever. It emits an `MqttExpiryEvent` for every removal. Messages that the server rejected do not count, and publishing a retained message again restarts its interval. MQTTnet also ignores the Will Delay Interval, and `EnforceExpiry` does not change that.
- `Reject` refuses a connection, a message, a subscription, or an unsubscription with one call. The reason code must be a failure code. MQTTnet does not send a reason text for a refused unsubscription.

```csharp
using MQTTnet.Protocol;
using MQTTnet.Rx.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

var capabilities = new MqttAdvertisedCapabilities
{
    ServerKeepAlive = 30,
    ReceiveMaximum = 20,
    MaximumPacketSize = 65_536,
    MaximumQualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce,
};

var options = new MqttServerLifetimeOptions
{
    ConfigureBeforeStart = server => new MultipleDisposable(
        server.AdvertiseCapabilities(capabilities),
        server.EnforceExpiry(TimeSpan.FromMinutes(1)).Subscribe(static expired =>
            Console.WriteLine($"Removed {expired.Kind}: {expired.Name}")),
        server.InterceptingPublish().Subscribe(static message =>
        {
            if (message.ApplicationMessage.Topic.StartsWith("internal/", StringComparison.Ordinal))
            {
                message.Reject(MqttPubAckReasonCode.NotAuthorized, "This topic is reserved.", false);
            }
        }),
        server.InterceptingSubscription().Subscribe(static subscription =>
        {
            if (subscription.TopicFilter.Topic == "#")
            {
                subscription.Reject(MqttSubscribeReasonCode.NotAuthorized);
            }
        })),
};

using var broker = Create.MqttServer(static builder => builder.WithDefaultEndpoint().Build(), options).Subscribe();
Console.ReadLine();
```

### Enhanced authentication of the server

`ExchangeEnhancedAuthentication` and `ObserveExchangeEnhancedAuthentication` accept a callback that configures the data to send.

```csharp
using MQTTnet.Protocol;
using MQTTnet.Rx.Server;
using MQTTnet.Server;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;
using ReactiveUI.Primitives.Disposables;

var options = new MqttServerLifetimeOptions
{
    ConfigureBeforeStart = static server =>
    {
        // The broker waits for a handler of the MQTTnet event, so the exchange can finish before the client is accepted.
        server.ValidatingConnectionAsync += AuthenticateAsync;
        return new ActionDisposable(() => server.ValidatingConnectionAsync -= AuthenticateAsync);
    },
};

using var broker = Create.MqttServer(static builder => builder.WithDefaultEndpoint().Build(), options).Subscribe();
Console.ReadLine();

static async Task AuthenticateAsync(ValidatingConnectionEventArgs connection)
{
    if (connection.AuthenticationMethod != "example")
    {
        connection.Reject(MqttConnectReasonCode.BadAuthenticationMethod);
        return;
    }

    var answer = await connection
        .ObserveExchangeEnhancedAuthentication(static exchange => exchange.WithAuthenticationData("challenge"u8.ToArray()))
        .FirstAsync();
    if (!answer.AuthenticationData.AsSpan().SequenceEqual("response"u8))
    {
        connection.Reject(MqttConnectReasonCode.NotAuthorized, "The answer is wrong.");
    }
}
```

### Fluent server operations, properties, and configuration

Every task-returning `MqttServer` operation has an ordinary observable and an async-observable form. This includes start/stop, client disconnect and broker-side subscribe/unsubscribe, retained-message query/update/delete, client/session queries, and injected application messages. The injection pair is named `InjectApplicationMessageOperation`/`ObserveInjectApplicationMessage` because MQTTnet already owns the instance name `InjectApplicationMessage`.

`GetRetainedMessage` and `ObserveRetainedMessage` emit `null` when the topic has no retained message. `GetSession` and `DisconnectClient` fail with an `InvalidOperationException` when the client is unknown.

For MQTTnet methods that do not accept a cancellation token, cancelling an async-observable subscription stops waiting for and emitting the result; it cannot cancel broker work already running inside MQTTnet. Injected-message and enhanced-authentication operations pass cancellation into MQTTnet directly.

`Create.MqttServer(...)` emits an already-started, reference-count-owned server. Do not call the direct `Start` or `Stop` wrappers on that emitted instance; dispose the factory subscription/session and let it own the lifecycle. Use `Start`/`ObserveStart` and `Stop`/`ObserveStop` only with an independently created `MqttServer`.

`Properties()` captures `AcceptNewConnections`, `IsStarted`, and a safe copy of `ServerSessionItems`. Generic `Property`/`ObserveProperty`, snapshot streams, `AcceptNewConnectionsValue`/`ObserveAcceptNewConnections`, session-item snapshots, and distinct lifecycle streams expose all public server state. `WithAcceptNewConnections`, server-session item methods, and `ConfigureServer` preserve the receiver for fluent composition; the same configuration method is available on ordinary and async-observable server sequences. `ConfigureOptions` on MQTTnet's server, stop, and client-disconnect builders provides receiver-preserving access to the complete options objects.

Values returned by `GetClients` and `GetSessions` remain reactive. The query result types are `IList<MqttClientStatus>`, `MqttApplicationMessage`, `IList<MqttApplicationMessage>`, `MqttSessionStatus`, and `IList<MqttSessionStatus>`. `MqttClientStatus` exposes complete property snapshots plus disconnect/`ObserveDisconnect`, `ResetStatisticsOperation`/`ObserveResetStatistics`, and `WithSession`. `MqttSessionStatus` exposes complete snapshots, fluent session-item changes, and paired queue-clear, delete, deliver, and enqueue operations. `TryEnqueueApplicationMessage` returns `MqttSessionEnqueueResult`, retaining both the queue decision and optional `InjectMqttApplicationMessageResult`. Connection validation exposes `ExchangeEnhancedAuthentication`/`ObserveExchangeEnhancedAuthentication` and returns `ExchangeEnhancedAuthenticationResult`.

| Configuration/operation | Supported forms |
| --- | --- |
| disconnect client | `DisconnectClient` / `ObserveDisconnectClient` with options or builder callback |
| stop independently owned server | parameterless, `MqttServerStopOptions`, or builder callback |
| broker-side subscribe | topic-filter collection or `MqttTopicFilterBuilder` callback |
| broker-side unsubscribe | client ID plus topic-name collection |
| options mutation | `ConfigureOptions` on server, stop, and client-disconnect builders |
| server sequence configuration | `ConfigureServer` on `IObservable<MqttServer>` and `IObservableAsync<MqttServer>` |

```csharp
using MQTTnet;
using MQTTnet.Rx.Server;
using ReactiveUI.Primitives;

using var broker = Create.MqttServer(builder => builder.Build()).Subscribe(session =>
{
    session.Server
        .WithAcceptNewConnections(true)
        .WithServerSessionItem("environment", "production");

    session.Disposable.Add(session.Server.IsStartedChanges().Subscribe(Console.WriteLine));
    session.Disposable.Add(session.Server.GetClients().Subscribe(clients =>
    {
        foreach (var client in clients)
        {
            var clientState = client.Properties();
            var sessionState = client.Session.Properties();
            Console.WriteLine($"{clientState.Id}: {clientState.BytesReceived} bytes; " +
                              $"queued={sessionState.PendingApplicationMessagesCount}");
        }
    }));
    session.Disposable.Add(session.Server
        .UpdateRetainedMessage(new MqttApplicationMessageBuilder()
            .WithTopic("status/broker")
            .WithPayload("online")
            .WithRetainFlag()
            .Build())
        .Subscribe());
});
```

### Complete server event list

Every event below has an ordinary observable method and an `Observe...` async-observable method.

| Ordinary method | Async-observable method |
| --- | --- |
| `ApplicationMessageEnqueuedOrDropped` | `ObserveApplicationMessageEnqueuedOrDropped` |
| `ApplicationMessageNotConsumed` | `ObserveApplicationMessageNotConsumed` |
| `ClientAcknowledgedPublishPacket` | `ObserveClientAcknowledgedPublishPacket` |
| `ClientConnected` | `ObserveClientConnected` |
| `ClientDisconnected` | `ObserveClientDisconnected` |
| `ClientSubscribedTopic` | `ObserveClientSubscribedTopic` |
| `ClientUnsubscribedTopic` | `ObserveClientUnsubscribedTopic` |
| `InterceptingClientEnqueue` | `ObserveInterceptingClientEnqueue` |
| `InterceptingInboundPacket` | `ObserveInterceptingInboundPacket` |
| `InterceptingOutboundPacket` | `ObserveInterceptingOutboundPacket` |
| `InterceptingPublish` | `ObserveInterceptingPublish` |
| `InterceptingSubscription` | `ObserveInterceptingSubscription` |
| `InterceptingUnsubscription` | `ObserveInterceptingUnsubscription` |
| `LoadingRetainedMessage` | `ObserveLoadingRetainedMessage` |
| `PreparingSession` | `ObservePreparingSession` |
| `QueuedApplicationMessageOverwritten` | `ObserveQueuedApplicationMessageOverwritten` |
| `RetainedMessageChanged` | `ObserveRetainedMessageChanged` |
| `RetainedMessagesCleared` | `ObserveRetainedMessagesCleared` |
| `SessionDeleted` | `ObserveSessionDeleted` |
| `Started` | `ObserveStarted` |
| `Stopped` | `ObserveStopped` |
| `ValidatingConnection` | `ObserveValidatingConnection` |

`PreparingSession` carries no data, because MQTTnet does not say which session it creates.

## ASP.NET Core hosting

`MQTTnet.Rx.AspNetCore` wraps every non-obsolete `MQTTnet.AspNetCore` registration and hosting entry point with receiver-preserving fluent methods. It also projects hosted-server state and connection operations into ordinary and cancellation-aware asynchronous observables. The matching `MQTTnet.Rx.Server` package is transitive, so hosted brokers also receive the complete server event, operation, property, and configuration surface.

```csharp
using MQTTnet.Rx.AspNetCore;
using MQTTnet.Rx.Server;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .WithMqttConnections()
    .WithMqttServer(options => options
        .WithoutDefaultEndpoint());

var app = builder.Build();
app.MapMqttEndpoint("/mqtt");

app.ConfigureMqttServer(server => server
    .WithAcceptNewConnections(true)
    .WithServerSessionItem("environment", app.Environment.EnvironmentName));

await app.RunAsync();
```

The fluent service surface includes hosted-server overloads for prebuilt options, options-builder callbacks, and service-aware `AspNetMqttServerOptionsBuilder` callbacks, plus MQTT logging, connection-handler, connection infrastructure, TCP adapter, and WebSocket adapter registration. Endpoint and pipeline methods cover `MapMqtt`, `UseMqtt`, and `UseMqttServer`. MQTTnet's obsolete `UseMqttEndpoint` is intentionally not wrapped; use `MapMqttEndpoint` with endpoint routing.

Further hosting methods:

| Method | Purpose |
| --- | --- |
| `ListenMqtt`, `ListenMqttTls` | Add MQTT listeners to Kestrel. They need `WithMqttConnections`. |
| `MapMqttEndpoint(pattern, configure)` | Configures the connection and returns the endpoint builder, for example for `RequireAuthorization` |
| `MapMqttWebSocket(pattern)` | Accepts WebSocket clients with the MQTTnet WebSocket adapter. It needs `WithMqttWebSocketServerAdapter` in the services and `UseWebSockets` before the endpoints. Other requests receive status 400. Open connections are aborted when the application stops, so the shutdown does not wait for the clients. |
| `AttachToMqttServer(attach)` | Keeps a subscription to the hosted server and disposes it when the application stops |

```csharp
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using MQTTnet.Rx.AspNetCore;
using MQTTnet.Rx.Server;
using ReactiveUI.Primitives;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(static kestrel =>
{
    kestrel.ListenLocalhost(8080);
    kestrel.ListenMqtt(1883);
    kestrel.ListenMqttTls(8883, static https =>
    {
        https.ServerCertificate = X509CertificateLoader.LoadPkcs12FromFile(
            "broker.pfx",
            Environment.GetEnvironmentVariable("BROKER_PFX_PASSWORD"));
        https.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
    });
});
builder.Services
    .WithMqttServer(static options => options.WithoutDefaultEndpoint())
    .WithMqttConnections()
    .WithMqttWebSocketServerAdapter();

var app = builder.Build();
app.UseWebSockets();
app.MapMqttEndpoint("/mqtt", static options => options.WebSockets.CloseTimeout = TimeSpan.FromSeconds(2))
    .RequireHost("localhost");
app.MapMqttWebSocket("/mqtt-raw");

// The subscription ends when the application stops.
app.AttachToMqttServer(static server => server.ClientConnected().Subscribe(
    static client => Console.WriteLine($"Connected: {client.ClientId}")));
await app.RunAsync();
```

`MqttHostedServer` exposes `WithAcceptNewConnections`, server-session item configuration, `IsStartedChanges()`, and `ObserveIsStarted()`. `MqttConnectionContext` exposes a complete `MqttConnectionProperties` snapshot, statistics reset, and reactive connect, disconnect, send, and receive operations. `ReceivePackets` and `ObserveReceivePackets` emit packets until the connection ends, and fail with an `MqttCommunicationException` when the peer closes the connection. Low-level MQTTnet buffer, pipe, and socket implementation types remain available from `MQTTnet.AspNetCore` but are not hosting configuration. The transport adapters' `ClientHandler` delegates are also intentionally not replaceable: MQTTnet owns them while the broker is running, and overriding them would bypass broker session processing.

The `.Reactive` package compiles the same source in `MQTTnet.Rx.AspNetCore.Reactive`; import `MQTTnet.Rx.Server.Reactive` for base-server extensions and use the corresponding System.Reactive operators and `Unit` values.

## Industrial bridges

The industrial packages bridge device values to MQTT and MQTT payloads back to devices. The application remains responsible for creating and configuring the driver object; the examples use `GetConfigured...` placeholders for that application-specific work.

The native driver packages are transitive dependencies. Keep the configured driver object to use its complete API, including transport configuration, diagnostics, bulk operations, device-specific commands, and lifecycle events. MQTT bridges compose with these objects and native observable streams.

For publications that need MQTT v5 properties, use a full `MqttApplicationMessage` factory instead of a text payload factory. `PublishABPlcTag`, `PublishS7PlcTag`, `PublishOmronPlcTag`, `PublishMitsubishiTag`, and `PublishTcPlcTag` accept complete-message factories. `PublishModbusMessages` accepts native reading or slave-event streams. Client `PublishMessage` overloads also accept complete-message streams. These paths preserve binary payloads, content type, response topic, correlation data, expiry, user properties, QoS, and retain settings.

All bridges provide ordinary raw-client and resilient-client forms. Async-observable forms use `IObservableAsync<IMqttClient>` or `IObservableAsync<IResilientMqttClient>` and return `IObservableAsync<T>` for publications. Static `Create` methods are compatibility forwarders; extension methods are normally clearer and, for S7/TwinCAT subscriptions, preserve the returned lifetime handle.

The client model changes the publication result but not the bridge's device arguments:

| MQTT client sequence | Publication result |
| --- | --- |
| `IObservable<IMqttClient>` | `IObservable<MqttClientPublishResult>` |
| `IObservable<IResilientMqttClient>` | `IObservable<ApplicationMessageProcessedEventArgs>` |
| `IObservableAsync<IMqttClient>` | `IObservableAsync<MqttClientPublishResult>` |
| `IObservableAsync<IResilientMqttClient>` | `IObservableAsync<ApplicationMessageProcessedEventArgs>` |

For example, the same Modbus master can feed resilient and async-observable clients. The other industrial packages follow the same receiver/result pattern with their device-specific arguments:

```csharp
using IoT.Driver.ModbusRx.Device;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Modbus;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Async;

ModbusIpMaster master = GetConfiguredModbusMaster();
var modbus = MQTTnet.Rx.Modbus.Create.FromMaster(master);

var resilientClients = MQTTnet.Rx.Client.Create.ResilientMqttClient()
    .WithResilientClientOptions(options => options.WithClientOptions(mqtt => mqtt
        .WithTcpServer("localhost", 1883)));

using var resilientPublishing = resilientClients
    .PublishInputRegisters(modbus, "plant/input", 0, 8)
    .Subscribe(result => Console.WriteLine(result.Exception));

var asyncClients = MQTTnet.Rx.Client.Create.MqttClientSignal()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));
var asyncModbus = MQTTnet.Rx.Modbus.ObservableAsyncCreateExtensions.FromMasterAsync(master);
var asyncPublishing = asyncClients.PublishInputRegisters(asyncModbus, "plant/input-async", 0, 8);

await using var asyncLifetime = await asyncPublishing.SubscribeAsync(
    (result, _) =>
    {
        Console.WriteLine(result.ReasonCode);
        return ValueTask.CompletedTask;
    });

static ModbusIpMaster GetConfiguredModbusMaster() => throw new NotImplementedException();
```

Keep the returned `IDisposable` or `IAsyncDisposable` for as long as the device-to-MQTT bridge should run. An async resilient bridge uses `ResilientMqttClientSignal()` with the same call and emits `ApplicationMessageProcessedEventArgs`.

### Failure handling

A bridge does not end because of one failed payload, value, or device write. It reports the failure and continues with the next message. Writes of one bridge run one after the other, in the order in which the messages arrive.

- MQTT-to-device methods have an overload that takes `Action<Exception>? onError`. Without a callback, or with `null`, failures go to `System.Diagnostics.Trace` as errors.
- Device-to-MQTT methods skip a value that they cannot convert or format, write the failure to `Trace`, and publish the next one.
- An exception that the callback throws is traced and does not end the bridge.
- Publications that use a complete `MqttApplicationMessage` factory still pass a factory failure to the subscriber, and the sequence ends.

| Package | Methods with `onError` |
| --- | --- |
| Allen-Bradley | `SubscribeABPlcTag`, `SubscribeABPlcTags`, `SubscribeABLogicalTags` |
| Mitsubishi | `SubscribeMitsubishiTag`, `SubscribeMitsubishiTags` |
| Modbus | `SubscribeWrite` (synchronous and asynchronous writer), `SubscribeWriteSingleRegister`, `SubscribeWriteMultipleRegisters`, `SubscribeWriteSingleCoil`, `SubscribeWriteMultipleCoils`, `Poll` |
| Omron | `SubscribeOmronPlcTag`, `SubscribeOmronPlcTagOrdered`, `SubscribeOmronLogicalTags` |
| S7 | `SubscribeS7PlcTag`, `SubscribeS7PlcTags`, `SubscribeS7LogicalTags` |
| Serial port | `SubscribeSerialPortWriteLine`, `SubscribeSerialPortWrite` (text and bytes), `SubscribeSerialPortWriteBytes` |
| TwinCAT | `SubscribeTcTag`, `SubscribeTcLogicalTag`, `SubscribeTcLogicalTags`, `SubscribeTcStructMember`, `SubscribeTcStructWrite` |

```csharp
using System.Globalization;
using IoT.Driver.ABPlcRx;
using IoT.Driver.Core;
using IoT.Driver.S7PlcRx;
using IoT.Driver.Serial;
using MQTTnet.Rx.ABPlc;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.S7Plc;
using MQTTnet.Rx.SerialPort;
using ReactiveUI.Primitives;

var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var speed = clients.SubscribeABPlcTag(
    "plc/ab/line-speed/set",
    "LineSpeed",
    GetAllenBradleyPlc(),
    static payload => int.Parse(payload, CultureInfo.InvariantCulture),
    static error => Console.Error.WriteLine($"Line speed: {error.Message}"));

using var pressure = clients.SubscribeS7PlcTag(
    "plc/s7/pressure/set",
    GetPressureTag(),
    GetS7Plc(),
    static payload => double.Parse(payload, CultureInfo.InvariantCulture),
    static error => Console.Error.WriteLine($"Pressure: {error.Message}"));

using var display = clients.SubscribeSerialPortWriteLine(
    "serial/display",
    GetSerialPort(),
    static payload => payload.ToUpperInvariant(),
    static error => Console.Error.WriteLine($"Display: {error.Message}"));

static IABPlcRx GetAllenBradleyPlc() => throw new NotImplementedException();
static IRxS7 GetS7Plc() => throw new NotImplementedException();
static LogicalTagKey<double> GetPressureTag() => throw new NotImplementedException();
static ISerialPortRx GetSerialPort() => throw new NotImplementedException();
```

What the drivers report about a device write:

- **Allen-Bradley**: every variable that the PLC rejects or that the connection does not know. `SubscribeABPlcTag` writes also when `AutoWriteValue` is `false`.
- **S7**: an unknown tag, a missing value, and a value of the wrong type. `SubscribeS7LogicalTags` also reports every tag whose write failed. For the other methods, a write that the PLC rejects appears only in `LastError` of the S7 connection.
- **TwinCAT**: failed logical-tag writes. A value write that the PLC rejects appears only in `ErrorReceived` of the ADS client.

**Old messages.** The MQTT-to-device methods never write a message that arrived before the bridge was started. This matters when another pipeline of the same client already uses the topic filter. While the bridge waits for its client, at its start or after a failure of the client sequence, it has no subscription of its own. It then writes only the latest message that another pipeline of the same client and filter received in that time.

A retained message is written whenever the broker sends it to the client while the bridge runs:

- The broker sends it for a new broker subscription. When another pipeline already uses the topic filter, the bridge makes no new subscription and does not write the retained message at its start. Start the bridge first, or give it its own client, if it must apply the retained value at its start.
- The broker can send it again later: after a reconnect without a kept session, when another pipeline asks for a higher quality of service, or when the same client subscribes to an overlapping filter such as `#`. Do not publish a command as a retained message when it must not run again.

### Payload formats

- Scalar values are written as text with the invariant culture.
- Bulk values and arrays are written as JSON. JSON has no form for NaN and infinite numbers, so they are written as the strings `"NaN"`, `"Infinity"`, and `"-Infinity"`.
- The default bulk payload of `PublishABPlcTags` and `PublishS7PlcTags` is one JSON object with a property for each variable.
- Bulk values of types that your application defines need reflection-based JSON, which trimmed applications disable. Use the overload with a payload formatter there.

A payload formatter with source-generated JSON works everywhere:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using IoT.Driver.ABPlcRx;
using MQTTnet.Rx.ABPlc;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Modbus;
using ReactiveUI.Primitives;

string json = new Recipe("Mix", 90).Serialize(RecipeContext.Default.Recipe);
Recipe? recipe = json.DeSerialize(RecipeContext.Default.Recipe);
Console.WriteLine(recipe?.Name);

var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));
using var publish = clients
    .PublishABPlcTags(
        "plc/ab/recipe",
        GetAllenBradleyPlc(),
        static values => JsonSerializer.Serialize((Recipe)values["ActiveRecipe"]!, RecipeContext.Default.Recipe),
        "ActiveRecipe")
    .Subscribe();

static IABPlcRx GetAllenBradleyPlc() => throw new NotImplementedException();

internal sealed record Recipe(string Name, int Seconds);

[JsonSerializable(typeof(Recipe))]
internal sealed partial class RecipeContext : JsonSerializerContext;
```

### Allen-Bradley

`PublishABPlcTag<T>` observes a PLC variable and publishes its values. `SubscribeABPlcTag<T>` parses MQTT text and writes it to the PLC. The `params T[] typeWitness` parameter on publication exists for generic inference; explicit `<T>` is usually clearer.

```csharp
using IoT.Driver.ABPlcRx;
using MQTTnet.Rx.ABPlc;
using MQTTnet.Rx.Client;
using ReactiveUI.Primitives;

IABPlcRx plc = GetConfiguredAllenBradleyClient();
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var publish = clients
    .PublishABPlcTag<int>("plc/ab/line-speed", "LineSpeed", plc)
    .Subscribe();

using var write = clients.SubscribeABPlcTag(
    "plc/ab/line-speed/set",
    "LineSpeed",
    plc,
    static payload => int.Parse(payload, System.Globalization.CultureInfo.InvariantCulture));

static IABPlcRx GetConfiguredAllenBradleyClient() => throw new NotImplementedException();
```

### Mitsubishi

Mitsubishi bridges use a typed `LogicalTagKey<T>` and `MitsubishiLogicalTagClient`. Publication accepts a `Func<T,string>` formatter. Subscription accepts a `Func<string,T>` parser, a required-but-nullable error callback (pass `null` to omit it), and a cancellation token; writes are serialized and disposal cancels pending work.

```csharp
using IoT.Driver.Core;
using IoT.Driver.MitsubishiRx;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Mitsubishi;
using ReactiveUI.Primitives;

MitsubishiLogicalTagClient plc = GetConfiguredMitsubishiClient();
LogicalTagKey<int> speed = GetMitsubishiSpeedTag();
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var publish = clients
    .PublishMitsubishiTag(
        "plc/mitsubishi/speed",
        speed,
        plc,
        static value => value.ToString(System.Globalization.CultureInfo.InvariantCulture))
    .Subscribe();

using var write = clients.SubscribeMitsubishiTag(
    "plc/mitsubishi/speed/set",
    speed,
    plc,
    static payload => int.Parse(payload, System.Globalization.CultureInfo.InvariantCulture),
    onError: Console.Error.WriteLine,
    cancellationToken: CancellationToken.None);

static MitsubishiLogicalTagClient GetConfiguredMitsubishiClient() => throw new NotImplementedException();
static LogicalTagKey<int> GetMitsubishiSpeedTag() => throw new NotImplementedException();
```

### Omron

`PublishOmronPlcTag<T>` and `SubscribeOmronPlcTag<T>` use `IOmronPlcRx` and `LogicalTagKey<T>`. `SubscribeOmronPlcTag<T>` writes each value synchronously, so the MQTT client receives nothing else while the device is busy.

Use `SubscribeOmronPlcTagOrdered<T>` to await native writes in arrival order without blocking MQTT callbacks. Supply an error callback and cancellation token. Disposal or cancellation removes the subscription, cancels the active write, and discards queued writes. Both methods report parser, source, and write failures and continue. Raw and resilient clients and both observable variants are supported.

```csharp
using System.Globalization;
using IoT.Driver.Core;
using IoT.Driver.OmronPlcRx;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.OmronPlc;
using ReactiveUI.Primitives;

IOmronPlcRx plc = GetConfiguredOmronClient();
LogicalTagKey<int> speed = new("Speed");
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var publish = clients
    .PublishOmronPlcTag("plc/omron/speed", speed, plc)
    .Subscribe();

using var write = clients.SubscribeOmronPlcTag(
    "plc/omron/speed/set",
    speed,
    plc,
    static payload => int.Parse(payload, CultureInfo.InvariantCulture),
    static error => Console.Error.WriteLine($"The speed was not written: {error.Message}"));

Console.ReadLine();

static IOmronPlcRx GetConfiguredOmronClient() => throw new NotImplementedException();
```

### Siemens S7

Preferred extension APIs use `LogicalTagKey<T>` and return `IDisposable` for MQTT-to-PLC writes. Static `Create.SubscribeS7PlcTag` compatibility methods accept string variable names and return `void`; use the extension form when deterministic disposal matters.

```csharp
using IoT.Driver.Core;
using IoT.Driver.S7PlcRx;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.S7Plc;
using ReactiveUI.Primitives;

IRxS7 plc = GetConfiguredS7Client();
LogicalTagKey<double> pressure = GetS7PressureTag();
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var publish = clients
    .PublishS7PlcTag("plc/s7/pressure", pressure, plc)
    .Subscribe();

using var write = clients.SubscribeS7PlcTag(
    "plc/s7/pressure/set",
    pressure,
    plc,
    static payload => double.Parse(
        payload,
        System.Globalization.CultureInfo.InvariantCulture));

static IRxS7 GetConfiguredS7Client() => throw new NotImplementedException();
static LogicalTagKey<double> GetS7PressureTag() => throw new NotImplementedException();
```

### Serial port

`PublishSerialPort` buffers data between observable start and end delimiters and publishes complete frames. `SubscribeSerialPortWriteLine` appends the driver's line ending. `SubscribeSerialPortWrite` writes either a transformed string or byte array. The `timeOut` argument is expressed in milliseconds.

`SubscribeSerialPortWriteBytes` forwards the MQTT payload directly without UTF-8 decoding; contiguous payloads use their existing memory and segmented payloads are combined once. `PublishSerialPortReceiveCount` publishes native receive-count notifications. `PublishSerialPortMessages<T>` lets a source factory select any native serial stream and a message factory supply all MQTT properties. The framed `PublishSerialPort` overload also accepts a complete-message factory. Each form supports raw and resilient clients and ordinary and async observables.

```csharp
using IoT.Driver.Serial;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.SerialPort;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

ISerialPortRx port = GetConfiguredSerialPort();
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var publish = clients
    .PublishSerialPort(
        "serial/frames",
        port,
        startsWith: Signal.Return('<'),
        endsWith: Signal.Return('>'),
        timeOut: 1_000)
    .Subscribe();

using var writeLine = clients.SubscribeSerialPortWriteLine(
    "serial/write-line",
    port,
    static payload => payload);

using var writeBytes = clients.SubscribeSerialPortWrite(
    "serial/write-bytes",
    port,
    static payload => System.Text.Encoding.ASCII.GetBytes(payload));

static ISerialPortRx GetConfiguredSerialPort() => throw new NotImplementedException();
```

### TwinCAT

TwinCAT packages are Windows-only. Publication supports both `IRxTcAdsClient` and `IHashTableRx`. The `.Reactive` package takes a `CP.Collections.Reactive.HashTableRx` instead of `IHashTableRx`. MQTT-to-tag extension methods return `IDisposable`. The static compatibility `Create.SubscribeTcTag` methods return `void`, so prefer extension syntax for lifecycle ownership.

The TwinCAT driver brings `System.Reactive` into scope. Import `System.Reactive.Linq` instead of `ReactiveUI.Primitives` in files that use the lean TwinCAT package. With both, the compiler reports `Subscribe` as ambiguous (CS0121).

```csharp
using System.Reactive.Linq;
using CP.Collections;
using IoT.Driver.TwinCATRx;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.TwinCAT;

IRxTcAdsClient ads = GetConfiguredAdsClient();
IHashTableRx symbols = GetConfiguredSymbolTable();
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var publish = clients
    .PublishTcPlcTag<double>("plc/twincat/temperature", "MAIN.Temperature", ads)
    .Subscribe();

using var publishFromTable = clients
    .PublishTcPlcTag<double>("plc/twincat/pressure", "MAIN.Pressure", symbols)
    .Subscribe();

using var write = clients.SubscribeTcTag(
    "plc/twincat/temperature/set",
    "MAIN.Temperature",
    ads,
    static payload => double.Parse(
        payload,
        System.Globalization.CultureInfo.InvariantCulture));

static IRxTcAdsClient GetConfiguredAdsClient() => throw new NotImplementedException();
static IHashTableRx GetConfiguredSymbolTable() => throw new NotImplementedException();
```

The `IHashTableRx` overload family is available for publication in synchronous and asynchronous extension APIs. See the complete API for the precise current overload set.

#### Logical tags and structures

- `SubscribeTcTag` reports payload and source failures. The ADS connection reports rejected writes through its own `ErrorReceived` sequence.
- `SubscribeTcLogicalTag` and `SubscribeTcLogicalTags` write one message at a time for each `TwinCatLogicalTagClient`, because a structure member is written by reading and writing the whole structure. A write that the PLC does not confirm within 10 seconds is reported as a `TimeoutException`. Pass `writeTimeout` to change the limit, or `Timeout.InfiniteTimeSpan` to remove it.
- `PublishTcPlcTag` and `PublishTcPlcRead` have overloads that take a `JsonTypeInfo<T>` for structures that your application defines.

```csharp
using System.Globalization;
using System.Reactive.Linq;
using System.Text.Json.Serialization;
using IoT.Driver.Core;
using IoT.Driver.TwinCATRx;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.TwinCAT;

IRxTcAdsClient ads = GetConfiguredAdsClient();
TwinCatLogicalTagClient tags = GetConfiguredLogicalTags();
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var adsErrors = ads.ErrorReceived.Subscribe(static error => Console.Error.WriteLine($"ADS: {error.Message}"));

using var write = clients.SubscribeTcTag(
    "plc/twincat/temperature/set",
    "MAIN.Temperature",
    ads,
    static payload => double.Parse(payload, CultureInfo.InvariantCulture),
    ReportFailure);

using var writeTag = clients.SubscribeTcLogicalTag(
    "plc/twincat/speed/set",
    "Motor.Speed",
    tags,
    static payload => int.Parse(payload, CultureInfo.InvariantCulture),
    ReportFailure,
    writeTimeout: TimeSpan.FromSeconds(2));

using var writeTags = clients.SubscribeTcLogicalTags(
    "plc/twincat/recipe/set",
    tags,
    static payload =>
    [
        new LogicalTagValue("Recipe.Id", int.Parse(payload, CultureInfo.InvariantCulture), DateTimeOffset.UtcNow, "Good"),
        new LogicalTagValue("Recipe.Loaded", true, DateTimeOffset.UtcNow, "Good"),
    ],
    ReportFailure);

using var publish = clients
    .PublishTcPlcTag("plc/twincat/rig", "MAIN.Rig", ads, PlcJsonContext.Default.Rig)
    .Subscribe();

Console.ReadLine();

static void ReportFailure(Exception error) => Console.Error.WriteLine($"Not written: {error.Message}");
static IRxTcAdsClient GetConfiguredAdsClient() => throw new NotImplementedException();
static TwinCatLogicalTagClient GetConfiguredLogicalTags() => throw new NotImplementedException();

internal sealed record Rig(double Pressure, double Temperature);

[JsonSourceGenerationOptions(NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals)]
[JsonSerializable(typeof(Rig))]
internal sealed partial class PlcJsonContext : JsonSerializerContext;
```

`PublishTcStructure` reports a member that cannot be published to `TwinCatStructureOptions.ErrorHandler`, or to `Trace` when no handler is set. The other members and later changes are still published. A failed publish is not repeated; set `RepublishInterval` to send all members regularly.

```csharp
using System.Reactive.Linq;
using CP.Collections;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.TwinCAT;

HashTableRx rig = GetLinkedStructure();
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var publish = clients.PublishTcStructure(
    rig,
    new TwinCatStructureOptions
    {
        TopicPrefix = "plc/twincat/rig",
        RepublishInterval = TimeSpan.FromSeconds(30),
        ErrorHandler = static error => Console.Error.WriteLine($"Not published: {error.Message}"),
    }).Subscribe();

Console.ReadLine();

static HashTableRx GetLinkedStructure() => throw new NotImplementedException();
```

### Modbus

Modbus has the broadest bridge surface. `Create.FromMaster` wraps an existing `ModbusIpMaster`; `Create.FromFactory` creates one per subscription. Their state sequence reports connection status, an optional error, and the active master. Async code can use the public `FromMasterAsync` and `FromFactoryAsync` delegates.

For native RTU or ASCII masters, use `Create.FromSerialMaster` for a caller-owned `IModbusSerialMaster` or `Create.FromSerialFactory` for a subscription-owned master. `ObservableAsyncCreateExtensions.FromSerialMaster` and `FromSerialFactory` provide their async-observable forms. Native serial operations, custom requests, diagnostics, and slave events can feed `PublishModbusMessages<TReading>` with a complete-message factory.

#### Poll and publish

```csharp
using IoT.Driver.ModbusRx;
using IoT.Driver.ModbusRx.Device;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Modbus;
using ReactiveUI.Primitives;

ModbusIpMaster master = GetConfiguredModbusMaster();
var modbus = MQTTnet.Rx.Modbus.Create.FromMaster(master);
var scopedModbus = MQTTnet.Rx.Modbus.Create.FromFactory(GetConfiguredModbusMaster);
var asyncScopedModbus = MQTTnet.Rx.Modbus.ObservableAsyncCreateExtensions
    .FromFactoryAsync(GetConfiguredModbusMaster);
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var inputRegisters = clients.PublishInputRegisters(
    modbus,
    topic: "modbus/input-registers",
    startAddress: 0,
    numberOfPoints: 8,
    interval: 250,
    qos: MqttQualityOfServiceLevel.AtLeastOnce,
    retain: false).Subscribe();

using var holdingRegisters = clients.PublishHoldingRegisters(
    scopedModbus,
    "modbus/holding-registers",
    startAddress: 0,
    numberOfPoints: 8,
    interval: 500).Subscribe();

using var discreteInputs = clients.PublishInputs(
    modbus,
    "modbus/inputs",
    startAddress: 0,
    numberOfPoints: 16,
    interval: 250).Subscribe();

using var coils = clients.PublishCoils(
    modbus,
    "modbus/coils",
    startAddress: 0,
    numberOfPoints: 16,
    interval: 250).Subscribe();

static ModbusIpMaster GetConfiguredModbusMaster() => throw new NotImplementedException();
```

Every read family has raw/resilient and synchronous/async-observable forms, with overloads for default point counts/intervals and explicit QoS/retain values. Raw forms emit `MqttClientPublishResult`; resilient forms emit `ApplicationMessageProcessedEventArgs`.

#### Polling and reconnection

The four publishers read for the first time as soon as a master is connected, and never start a read before the last one has ended. After a failed read a bridge waits with an increasing delay of at most five seconds (or the polling interval, if that is longer) and subscribes to the master sequence again. `Create.FromFactory` therefore creates a new master after a connection loss. A master that you pass to `Create.FromMaster` stays yours: the bridges never dispose it.

MQTT-to-Modbus bridges also subscribe to the master sequence again after a failed write. A message that arrives while no master is connected is reported and not written later.

`Poll` offers the same reading loop for any Modbus operation, for IP and serial masters, as `IObservable<T>` and `IObservableAsync<T>`. Combine it with `PublishModbusMessages` to choose the payload and the MQTT properties, and to receive read failures:

```csharp
using System.Globalization;
using IoT.Driver.ModbusRx.Device;
using MQTTnet;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Modbus;
using ReactiveUI.Primitives;

var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));
var modbus = MQTTnet.Rx.Modbus.Create.FromFactory(ConnectMaster);

var temperatures = modbus.Poll(
    static master => master.ReadInputRegistersAsync(0, 2),
    TimeSpan.FromSeconds(1),
    static error => Console.Error.WriteLine($"Modbus read: {error.Message}"));

using var publish = clients
    .PublishModbusMessages(temperatures, static registers => new MqttApplicationMessageBuilder()
        .WithTopic("modbus/temperature")
        .WithPayload((registers[0] / 10M).ToString(CultureInfo.InvariantCulture))
        .Build())
    .Subscribe();

using var write = clients.SubscribeWrite(
    modbus,
    "modbus/setpoint",
    static payload => ushort.Parse(payload, CultureInfo.InvariantCulture),
    static (master, value) => master.WriteSingleRegisterAsync(100, value),
    static error => Console.Error.WriteLine($"Modbus write: {error.Message}"));

static ModbusIpMaster ConnectMaster() => throw new NotImplementedException();
```

#### Custom payloads

`PublishModbus<TPayload>` accepts a reader sequence containing `(Connected, Error, Data)` and a payload factory. `TPayload` is constrained to `notnull`; strings and byte arrays are published directly.

```csharp
using System.Text.Json;
using IoT.Driver.ModbusRx.Device;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Modbus;
using ReactiveUI.Primitives;

var modbus = MQTTnet.Rx.Modbus.Create.FromFactory(GetConfiguredModbusMaster);
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

var reader = modbus
    .Poll(static master => master.ReadHoldingRegistersAsync(0, 8), TimeSpan.FromMilliseconds(500))
    .Select(registers => (
        Connected: true,
        Error: (Exception?)null,
        Data: (object?)new { Timestamp = DateTimeOffset.UtcNow, Registers = registers }));

using var custom = clients
    .PublishModbus(
        reader,
        "modbus/custom",
        static data => JsonSerializer.Serialize(data))
    .Subscribe();

static ModbusIpMaster GetConfiguredModbusMaster() => throw new NotImplementedException();
```

#### MQTT-to-Modbus writes

```csharp
using System.Globalization;
using IoT.Driver.ModbusRx.Device;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Modbus;

var modbus = MQTTnet.Rx.Modbus.Create.FromFactory(GetConfiguredModbusMaster);
var clients = MQTTnet.Rx.Client.Create.MqttClient()
    .WithClientOptions(options => options.WithTcpServer("localhost", 1883));

using var singleRegister = clients.SubscribeWriteSingleRegister(
    modbus,
    "modbus/write/register/10",
    address: 10,
    static (activeMaster, address, value) =>
        activeMaster.WriteSingleRegisterAsync(1, address, value).GetAwaiter().GetResult());

using var multipleRegisters = clients.SubscribeWriteMultipleRegisters(
    modbus,
    "modbus/write/registers",
    startAddress: 0,
    static (activeMaster, address, values) =>
        activeMaster.WriteMultipleRegistersAsync(1, address, values).GetAwaiter().GetResult());

using var singleCoil = clients.SubscribeWriteSingleCoil(
    modbus,
    "modbus/write/coil/5",
    address: 5,
    static (activeMaster, address, value) =>
        activeMaster.WriteSingleCoilAsync(1, address, value).GetAwaiter().GetResult());

using var multipleCoils = clients.SubscribeWriteMultipleCoils(
    modbus,
    "modbus/write/coils",
    startAddress: 0,
    static (activeMaster, address, values) =>
        activeMaster.WriteMultipleCoilsAsync(1, address, values).GetAwaiter().GetResult());

using var customWrite = clients.SubscribeWrite(
    modbus,
    "modbus/write/custom",
    static payload => ushort.Parse(payload, CultureInfo.InvariantCulture),
    static (activeMaster, value) =>
        activeMaster.WriteSingleRegisterAsync(1, 20, value));

static ModbusIpMaster GetConfiguredModbusMaster() => throw new NotImplementedException();
```

`SubscribeWrite<T>` accepts synchronous `Action<ModbusIpMaster,T>` and asynchronous `Func<ModbusIpMaster,T,Task>` writers. The single/multiple register and coil helpers provide typed parsing and address forwarding. `Serialize` and `DeSerialize<T>` are available as static compatibility methods and extension methods, implemented with `System.Text.Json`. Their overloads with a `JsonTypeInfo<T>` need no reflection.

## Public API reference

The signature reference below is generated from the source with `src/eng/export-public-api.cs`. It covers every public type of all twelve library packages. The XML documentation shipped with each assembly documents its public declarations and overloads.

The collapsed blocks use compact signature notation rather than complete compilation units. In particular, C# 14 extension blocks are shown as `extension(receiver) { member; }`, and implementation bodies are omitted. Use the feature examples above for copy/paste programs.

The matching `.Reactive` projects compile these same files with `REACTIVE_SHIM`; therefore every listed API is also present in the matching `.Reactive` namespace. Apply these substitutions when reading a signature:

- namespace `MQTTnet.Rx.<component>` becomes `MQTTnet.Rx.<component>.Reactive`;
- `RxVoid`/`RxUnit` completion values become `System.Reactive.Unit`;
- `ISequencer`/scheduler parameters become `System.Reactive.Concurrency.IScheduler`;
- grouped streams use `System.Reactive.Linq.IGroupedObservable<TKey,TElement>`.

<!-- PUBLIC_API_START -->

<details>
<summary>Type index (177 exported types)</summary>

- **MQTTnet.Rx.Client:** [`AcknowledgementExtensions`](#api-mqttnet-rx-client-acknowledgementextensions), [`ApplicationMessageProcessedEventArgs`](#api-mqttnet-rx-client-applicationmessageprocessedeventargs), [`ApplicationMessageSkipReason`](#api-mqttnet-rx-client-applicationmessageskipreason), [`ApplicationMessageSkippedEventArgs`](#api-mqttnet-rx-client-applicationmessageskippedeventargs), [`ClientOptionsExtensions`](#api-mqttnet-rx-client-clientoptionsextensions), [`ConnectingFailedEventArgs`](#api-mqttnet-rx-client-connectingfailedeventargs), [`ConnectionExtensions`](#api-mqttnet-rx-client-connectionextensions), [`Create`](#api-mqttnet-rx-client-create), [`CreateExtensions`](#api-mqttnet-rx-client-createextensions), [`EnhancedAuthenticationExtensions`](#api-mqttnet-rx-client-enhancedauthenticationextensions), [`FileResilientMqttClientStorage`](#api-mqttnet-rx-client-fileresilientmqttclientstorage), [`IResilientMqttClient`](#api-mqttnet-rx-client-iresilientmqttclient), [`IResilientMqttClientStorage`](#api-mqttnet-rx-client-iresilientmqttclientstorage), [`InMemoryResilientMqttClientStorage`](#api-mqttnet-rx-client-inmemoryresilientmqttclientstorage), [`InterceptingPublishMessageEventArgs`](#api-mqttnet-rx-client-interceptingpublishmessageeventargs), [`LastWillExtensions`](#api-mqttnet-rx-client-lastwillextensions), [`IGroupedObservable`](#api-mqttnet-rx-client-linq-igroupedobservable), [`LowLevelMqttClientOperationExtensions`](#api-mqttnet-rx-client-lowlevelmqttclientoperationextensions), [`LowLevelMqttClientProperties`](#api-mqttnet-rx-client-lowlevelmqttclientproperties), [`BufferPool`](#api-mqttnet-rx-client-memoryefficient-bufferpool), [`BufferScope`](#api-mqttnet-rx-client-memoryefficient-bufferscope), [`LowAllocExtensions`](#api-mqttnet-rx-client-memoryefficient-lowallocextensions), [`ObservableAsyncBridgeExtensions`](#api-mqttnet-rx-client-memoryefficient-observableasyncbridgeextensions), [`SpanParser`](#api-mqttnet-rx-client-memoryefficient-spanparser), [`MqttAcknowledgeResult`](#api-mqttnet-rx-client-mqttacknowledgeresult), [`MqttApplicationMessagePublishingExtensions`](#api-mqttnet-rx-client-mqttapplicationmessagepublishingextensions), [`MqttCapabilityViolation`](#api-mqttnet-rx-client-mqttcapabilityviolation), [`MqttClientAsyncAutoReconnectExtensions`](#api-mqttnet-rx-client-mqttclientasyncautoreconnectextensions), [`MqttClientConnectRejectedException`](#api-mqttnet-rx-client-mqttclientconnectrejectedexception), [`MqttClientExtensions`](#api-mqttnet-rx-client-mqttclientextensions), [`MqttClientOperationExtensions`](#api-mqttnet-rx-client-mqttclientoperationextensions), [`MqttClientOptionsExtensions`](#api-mqttnet-rx-client-mqttclientoptionsextensions), [`MqttClientProperties`](#api-mqttnet-rx-client-mqttclientproperties), [`MqttClientPropertyExtensions`](#api-mqttnet-rx-client-mqttclientpropertyextensions), [`MqttClientSequenceOperationExtensions`](#api-mqttnet-rx-client-mqttclientsequenceoperationextensions), [`MqttNetLoggerExtensions`](#api-mqttnet-rx-client-mqttnetloggerextensions), [`MqttPacketTrace`](#api-mqttnet-rx-client-mqttpackettrace), [`MqttPacketTraceExtensions`](#api-mqttnet-rx-client-mqttpackettraceextensions), [`MqttPacketTraceOptions`](#api-mqttnet-rx-client-mqttpackettraceoptions), [`MqttPayloadEncoding`](#api-mqttnet-rx-client-mqttpayloadencoding), [`MqttPendingMessagesOverflowStrategy`](#api-mqttnet-rx-client-mqttpendingmessagesoverflowstrategy), [`MqttPublishRejectedException`](#api-mqttnet-rx-client-mqttpublishrejectedexception), [`MqttReconnectContext`](#api-mqttnet-rx-client-mqttreconnectcontext), [`MqttReconnectPolicy`](#api-mqttnet-rx-client-mqttreconnectpolicy), [`MqttRequestOptions`](#api-mqttnet-rx-client-mqttrequestoptions), [`MqttRequestResponseExtensions`](#api-mqttnet-rx-client-mqttrequestresponseextensions), [`MqttRespondResult`](#api-mqttnet-rx-client-mqttrespondresult), [`MqttServerCapabilities`](#api-mqttnet-rx-client-mqttservercapabilities), [`MqttServerCapabilitiesExtensions`](#api-mqttnet-rx-client-mqttservercapabilitiesextensions), [`MqttServerCapability`](#api-mqttnet-rx-client-mqttservercapability), [`MqttServerRedirect`](#api-mqttnet-rx-client-mqttserverredirect), [`MqttServerRedirectExtensions`](#api-mqttnet-rx-client-mqttserverredirectextensions), [`MqttSharedSubscription`](#api-mqttnet-rx-client-mqttsharedsubscription), [`MqttSubscriptionRejectedException`](#api-mqttnet-rx-client-mqttsubscriptionrejectedexception), [`MqttSubscriptionResultExtensions`](#api-mqttnet-rx-client-mqttsubscriptionresultextensions), [`MqttUserPropertyValue`](#api-mqttnet-rx-client-mqttuserpropertyvalue), [`MqttdPublishExtensions`](#api-mqttnet-rx-client-mqttdpublishextensions), [`MqttdSubscribeExtensions`](#api-mqttnet-rx-client-mqttdsubscribeextensions), [`ObservableAsyncBridgeExtensions`](#api-mqttnet-rx-client-observableasyncbridgeextensions), [`ObservableBridgeCompatibilityExtensions`](#api-mqttnet-rx-client-observablebridgecompatibilityextensions), [`PacketInspectionExtensions`](#api-mqttnet-rx-client-packetinspectionextensions), [`PayloadExtensions`](#api-mqttnet-rx-client-payloadextensions), [`PayloadFormat`](#api-mqttnet-rx-client-payloadformat), [`PayloadInspector`](#api-mqttnet-rx-client-payloadinspector), [`ReactiveClientOperations`](#api-mqttnet-rx-client-reactiveclientoperations), [`ReactiveClientOperationsExtensions`](#api-mqttnet-rx-client-reactiveclientoperationsextensions), [`ReceivedMqttMessage`](#api-mqttnet-rx-client-receivedmqttmessage), [`ReceivedMqttMessageExtensions`](#api-mqttnet-rx-client-receivedmqttmessageextensions), [`ReconnectionResult`](#api-mqttnet-rx-client-reconnectionresult), [`ResilientMqttApplicationMessage`](#api-mqttnet-rx-client-resilientmqttapplicationmessage), [`ResilientMqttClientFactory`](#api-mqttnet-rx-client-resilientmqttclientfactory), [`ResilientMqttClientOperationExtensions`](#api-mqttnet-rx-client-resilientmqttclientoperationextensions), [`ResilientMqttClientOptions`](#api-mqttnet-rx-client-resilientmqttclientoptions), [`ResilientMqttClientOptionsBuilder`](#api-mqttnet-rx-client-resilientmqttclientoptionsbuilder), [`ResilientMqttClientProperties`](#api-mqttnet-rx-client-resilientmqttclientproperties), [`ResilientMqttClientPropertyExtensions`](#api-mqttnet-rx-client-resilientmqttclientpropertyextensions), [`ResilientMqttClientTransportExtensions`](#api-mqttnet-rx-client-resilientmqttclienttransportextensions), [`ResilientMqttRequestResponseExtensions`](#api-mqttnet-rx-client-resilientmqttrequestresponseextensions), [`ResilientProcessFailedEventArgs`](#api-mqttnet-rx-client-resilientprocessfailedeventargs), [`RetainedMessageExtensions`](#api-mqttnet-rx-client-retainedmessageextensions), [`SubscriptionIdentifierExtensions`](#api-mqttnet-rx-client-subscriptionidentifierextensions), [`SubscriptionsChangedEventArgs`](#api-mqttnet-rx-client-subscriptionschangedeventargs), [`TopicAliasExtensions`](#api-mqttnet-rx-client-topicaliasextensions), [`TopicDiagnostics`](#api-mqttnet-rx-client-topicdiagnostics), [`TopicDiagnosticsOptions`](#api-mqttnet-rx-client-topicdiagnosticsoptions), [`TopicFilterExtensions`](#api-mqttnet-rx-client-topicfilterextensions), [`TopicIssue`](#api-mqttnet-rx-client-topicissue), [`TopicIssueKind`](#api-mqttnet-rx-client-topicissuekind)
- **MQTTnet.Rx.Server:** [`Create`](#api-mqttnet-rx-server-create), [`FileMqttRetainedMessageStore`](#api-mqttnet-rx-server-filemqttretainedmessagestore), [`IMqttRetainedMessageModel`](#api-mqttnet-rx-server-imqttretainedmessagemodel), [`IMqttRetainedMessageStore`](#api-mqttnet-rx-server-imqttretainedmessagestore), [`MqttAdvertisedCapabilities`](#api-mqttnet-rx-server-mqttadvertisedcapabilities), [`MqttClientStatusExtensions`](#api-mqttnet-rx-server-mqttclientstatusextensions), [`MqttClientStatusProperties`](#api-mqttnet-rx-server-mqttclientstatusproperties), [`MqttExpiryEvent`](#api-mqttnet-rx-server-mqttexpiryevent), [`MqttExpiryKind`](#api-mqttnet-rx-server-mqttexpirykind), [`MqttRejectionExtensions`](#api-mqttnet-rx-server-mqttrejectionextensions), [`MqttRetainedMessageModel`](#api-mqttnet-rx-server-mqttretainedmessagemodel), [`MqttServerCapabilityExtensions`](#api-mqttnet-rx-server-mqttservercapabilityextensions), [`MqttServerCertificateProvider`](#api-mqttnet-rx-server-mqttservercertificateprovider), [`MqttServerConfigurationExtensions`](#api-mqttnet-rx-server-mqttserverconfigurationextensions), [`MqttServerEndpointExtensions`](#api-mqttnet-rx-server-mqttserverendpointextensions), [`MqttServerExpiryExtensions`](#api-mqttnet-rx-server-mqttserverexpiryextensions), [`MqttServerExtensions`](#api-mqttnet-rx-server-mqttserverextensions), [`MqttServerInjectionExtensions`](#api-mqttnet-rx-server-mqttserverinjectionextensions), [`MqttServerLifetimeOptions`](#api-mqttnet-rx-server-mqttserverlifetimeoptions), [`MqttServerMonitoringExtensions`](#api-mqttnet-rx-server-mqttservermonitoringextensions), [`MqttServerOperationExtensions`](#api-mqttnet-rx-server-mqttserveroperationextensions), [`MqttServerOptionsConfigurationExtensions`](#api-mqttnet-rx-server-mqttserveroptionsconfigurationextensions), [`MqttServerProperties`](#api-mqttnet-rx-server-mqttserverproperties), [`MqttServerPropertyExtensions`](#api-mqttnet-rx-server-mqttserverpropertyextensions), [`MqttServerSequenceConfigurationExtensions`](#api-mqttnet-rx-server-mqttserversequenceconfigurationextensions), [`MqttServerSession`](#api-mqttnet-rx-server-mqttserversession), [`MqttServerStatistics`](#api-mqttnet-rx-server-mqttserverstatistics), [`MqttServerTransportOptionsExtensions`](#api-mqttnet-rx-server-mqttservertransportoptionsextensions), [`MqttSessionEnqueueResult`](#api-mqttnet-rx-server-mqttsessionenqueueresult), [`MqttSessionStatusExtensions`](#api-mqttnet-rx-server-mqttsessionstatusextensions), [`MqttSessionStatusProperties`](#api-mqttnet-rx-server-mqttsessionstatusproperties), [`MqttUserPropertiesJsonConverter`](#api-mqttnet-rx-server-mqttuserpropertiesjsonconverter), [`ValidatingConnectionOperationExtensions`](#api-mqttnet-rx-server-validatingconnectionoperationextensions)
- **MQTTnet.Rx.AspNetCore:** [`MqttAspNetCoreHostingExtensions`](#api-mqttnet-rx-aspnetcore-mqttaspnetcorehostingextensions), [`MqttAspNetCoreServiceCollectionExtensions`](#api-mqttnet-rx-aspnetcore-mqttaspnetcoreservicecollectionextensions), [`MqttConnectionContextExtensions`](#api-mqttnet-rx-aspnetcore-mqttconnectioncontextextensions), [`MqttConnectionProperties`](#api-mqttnet-rx-aspnetcore-mqttconnectionproperties), [`MqttHostedServerExtensions`](#api-mqttnet-rx-aspnetcore-mqtthostedserverextensions), [`MqttKestrelExtensions`](#api-mqttnet-rx-aspnetcore-mqttkestrelextensions), [`MqttWebSocketServerAdapterExtensions`](#api-mqttnet-rx-aspnetcore-mqttwebsocketserveradapterextensions)
- **MQTTnet.Rx.Extensions.Rpc:** [`MqttRpcHandledRequest`](#api-mqttnet-rx-extensions-rpc-mqttrpchandledrequest), [`MqttRpcReactiveExtensions`](#api-mqttnet-rx-extensions-rpc-mqttrpcreactiveextensions), [`MqttRpcRequest`](#api-mqttnet-rx-extensions-rpc-mqttrpcrequest), [`MqttRpcResponderExtensions`](#api-mqttnet-rx-extensions-rpc-mqttrpcresponderextensions), [`MqttRpcSequenceExtensions`](#api-mqttnet-rx-extensions-rpc-mqttrpcsequenceextensions), [`MqttRpcTimeoutExtensions`](#api-mqttnet-rx-extensions-rpc-mqttrpctimeoutextensions)
- **MQTTnet.Rx.Extensions.TopicTemplate:** [`MqttTopicTemplateMessage`](#api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatemessage), [`MqttTopicTemplateMessageExtensions`](#api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatemessageextensions), [`MqttTopicTemplateReactiveExtensions`](#api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatereactiveextensions), [`MqttTopicTemplateSequenceExtensions`](#api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatesequenceextensions), [`MqttTopicTemplateSubscriptionExtensions`](#api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatesubscriptionextensions)
- **MQTTnet.Rx.ABPlc:** [`ABPlcBulkMqttExtensions`](#api-mqttnet-rx-abplc-abplcbulkmqttextensions), [`ApplicationMessageBridgeExtensions`](#api-mqttnet-rx-abplc-applicationmessagebridgeextensions), [`Create`](#api-mqttnet-rx-abplc-create), [`CreateExtensions`](#api-mqttnet-rx-abplc-createextensions), [`ObservableAsyncCreateExtensionMixins`](#api-mqttnet-rx-abplc-observableasynccreateextensionmixins), [`ObservableAsyncCreateExtensions`](#api-mqttnet-rx-abplc-observableasynccreateextensions)
- **MQTTnet.Rx.Mitsubishi:** [`ApplicationMessageBridgeExtensions`](#api-mqttnet-rx-mitsubishi-applicationmessagebridgeextensions), [`MitsubishiBulkMqttExtensions`](#api-mqttnet-rx-mitsubishi-mitsubishibulkmqttextensions), [`MitsubishiMqttExtensions`](#api-mqttnet-rx-mitsubishi-mitsubishimqttextensions), [`ObservableAsyncCreateExtensions`](#api-mqttnet-rx-mitsubishi-observableasynccreateextensions)
- **MQTTnet.Rx.Modbus:** [`Create`](#api-mqttnet-rx-modbus-create), [`CreateExtensions`](#api-mqttnet-rx-modbus-createextensions), [`ModbusPollingExtensions`](#api-mqttnet-rx-modbus-modbuspollingextensions), [`ObservableAsyncCreateExtensionMixins`](#api-mqttnet-rx-modbus-observableasynccreateextensionmixins), [`ObservableAsyncCreateExtensions`](#api-mqttnet-rx-modbus-observableasynccreateextensions), [`SerializationExtensions`](#api-mqttnet-rx-modbus-serializationextensions)
- **MQTTnet.Rx.OmronPlc:** [`ApplicationMessageBridgeExtensions`](#api-mqttnet-rx-omronplc-applicationmessagebridgeextensions), [`ObservableAsyncCreateExtensions`](#api-mqttnet-rx-omronplc-observableasynccreateextensions), [`OmronOrderedWriteExtensions`](#api-mqttnet-rx-omronplc-omronorderedwriteextensions), [`OmronPlcBulkMqttExtensions`](#api-mqttnet-rx-omronplc-omronplcbulkmqttextensions), [`OmronPlcCreateExtensions`](#api-mqttnet-rx-omronplc-omronplccreateextensions)
- **MQTTnet.Rx.S7Plc:** [`ApplicationMessageBridgeExtensions`](#api-mqttnet-rx-s7plc-applicationmessagebridgeextensions), [`Create`](#api-mqttnet-rx-s7plc-create), [`ObservableAsyncCreateExtensions`](#api-mqttnet-rx-s7plc-observableasynccreateextensions), [`S7PlcBulkMqttExtensions`](#api-mqttnet-rx-s7plc-s7plcbulkmqttextensions), [`S7PlcExtensions`](#api-mqttnet-rx-s7plc-s7plcextensions)
- **MQTTnet.Rx.SerialPort:** [`Create`](#api-mqttnet-rx-serialport-create), [`ObservableAsyncCreateExtensions`](#api-mqttnet-rx-serialport-observableasynccreateextensions), [`SerialPortApplicationMessageExtensions`](#api-mqttnet-rx-serialport-serialportapplicationmessageextensions), [`SerialPortBinaryMqttExtensions`](#api-mqttnet-rx-serialport-serialportbinarymqttextensions), [`SerialPortMqttExtensions`](#api-mqttnet-rx-serialport-serialportmqttextensions)
- **MQTTnet.Rx.TwinCAT:** [`ApplicationMessageBridgeExtensions`](#api-mqttnet-rx-twincat-applicationmessagebridgeextensions), [`Create`](#api-mqttnet-rx-twincat-create), [`CreateExtensions`](#api-mqttnet-rx-twincat-createextensions), [`ObservableAsyncCreateExtensions`](#api-mqttnet-rx-twincat-observableasynccreateextensions), [`TwinCatStructureBridgeExtensions`](#api-mqttnet-rx-twincat-twincatstructurebridgeextensions), [`TwinCatStructureOptions`](#api-mqttnet-rx-twincat-twincatstructureoptions), [`TwinCatStructureValue`](#api-mqttnet-rx-twincat-twincatstructurevalue)

</details>

<a id="mqttnetrxclient-api"></a>
### `MQTTnet.Rx.Client`

<a id="api-mqttnet-rx-client-acknowledgementextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.AcknowledgementExtensions</code></summary>

```text
public static class AcknowledgementExtensions
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WithManualAcknowledge(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttAcknowledgeResult> AcknowledgeAfter(Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttAcknowledgeResult> AcknowledgeAfter(Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process, MqttApplicationMessageReceivedReasonCode failureReasonCode); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WithManualAcknowledge(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttAcknowledgeResult> AcknowledgeAfter(Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttAcknowledgeResult> AcknowledgeAfter(Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, Task> process, MqttApplicationMessageReceivedReasonCode failureReasonCode); }
extension(MqttApplicationMessageReceivedEventArgs args) { public IObservable<RxUnit> Acknowledge(); }
extension(MqttApplicationMessageReceivedEventArgs args) { public IObservableAsync<RxUnit> ObserveAcknowledge(); }
extension(MqttApplicationMessageReceivedEventArgs args) { public IObservable<RxUnit> Reject(MqttApplicationMessageReceivedReasonCode reasonCode, string? reason); }
extension(MqttApplicationMessageReceivedEventArgs args) { public IObservableAsync<RxUnit> ObserveReject(MqttApplicationMessageReceivedReasonCode reasonCode, string? reason); }
```
</details>

<a id="api-mqttnet-rx-client-applicationmessageprocessedeventargs"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ApplicationMessageProcessedEventArgs</code></summary>

```text
public sealed class ApplicationMessageProcessedEventArgs(ResilientMqttApplicationMessage applicationMessage, Exception? exception, MqttClientPublishResult? publishResult) : EventArgs
public ApplicationMessageProcessedEventArgs(ResilientMqttApplicationMessage applicationMessage, Exception? exception);
public ResilientMqttApplicationMessage ApplicationMessage { get; }
public Exception? Exception { get; }
public MqttClientPublishResult? PublishResult { get; }
public bool IsSuccess { get; }
```
</details>

<a id="api-mqttnet-rx-client-applicationmessageskipreason"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ApplicationMessageSkipReason</code></summary>

```text
public enum ApplicationMessageSkipReason
QueueFull = 0
Vetoed = 1
Expired = 2
Undeliverable = 3
```
</details>

<a id="api-mqttnet-rx-client-applicationmessageskippedeventargs"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ApplicationMessageSkippedEventArgs</code></summary>

```text
public sealed class ApplicationMessageSkippedEventArgs(ResilientMqttApplicationMessage applicationMessage, ApplicationMessageSkipReason reason) : EventArgs
public ApplicationMessageSkippedEventArgs(ResilientMqttApplicationMessage applicationMessage);
public ResilientMqttApplicationMessage ApplicationMessage { get; }
public ApplicationMessageSkipReason Reason { get; }
```
</details>

<a id="api-mqttnet-rx-client-clientoptionsextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ClientOptionsExtensions</code></summary>

```text
public static class ClientOptionsExtensions
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTls(Action<MqttClientTlsOptionsBuilder> configure); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsTargetHost(string targetHost); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsTrustChain(X509Certificate2Collection certificates); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsRevocationMode(X509RevocationMode revocationMode); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsApplicationProtocols(params SslApplicationProtocol[] protocols); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsCertificateSelection(Func<MqttClientCertificateSelectionEventArgs, X509Certificate> certificateSelectionHandler); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsClientCertificatesProvider(Func<X509CertificateCollection> certificatesProvider); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithWebSocketUri(string uri, Action<MqttClientWebSocketOptionsBuilder> configure); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithUserCredentials(Func<MqttClientOptions, (string UserName, byte[]? Password)> provider); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder ForAzureIotHub(string iotHubHostname, string deviceId, Func<string> sasTokenFactory); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder ForAwsIotCore(string endpoint, string clientId, X509Certificate2 certificate, bool useAlpn443); }
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WithAutoReconnect(); }
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WithAutoReconnect(TimeSpan? reconnectDelay); }
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WithAutoReconnect(TimeSpan? reconnectDelay, int maxReconnectAttempts); }
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WithAutoReconnect(MqttReconnectPolicy policy); }
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WithAutoReconnect(MqttReconnectPolicy policy, TimeProvider timeProvider); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsEnabled(); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsClientCertificate(X509Certificate2 certificate); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsClientCertificates(X509Certificate2Collection certificates); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsCertificateValidation(Func<MqttClientCertificateValidationEventArgs, bool> certificateValidationHandler); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsProtocols(SslProtocols sslProtocols); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithTlsTrustAllCertificates(); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithWebSocketUri(string uri); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithUserCredentials(string username, string password); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithUserCredentials(string username, byte[] password); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithSessionOptions(); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithSessionOptions(bool cleanStart); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithSessionOptions(bool cleanStart, uint sessionExpiryInterval); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithConnectionSettings(); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithConnectionSettings(TimeSpan? keepAlivePeriod); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithConnectionSettings(TimeSpan? keepAlivePeriod, TimeSpan? timeout); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder ForAzureIotHub(string iotHubHostname, string deviceId, string sasToken); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder ForAzureEventGrid(string hostname, string clientId, string authenticationName, X509Certificate2 certificate); }
```
</details>

<a id="api-mqttnet-rx-client-connectingfailedeventargs"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ConnectingFailedEventArgs</code></summary>

```text
public sealed class ConnectingFailedEventArgs(MqttClientConnectResult? connectResult, Exception exception, int attempt, TimeSpan? retryDelay) : EventArgs
public ConnectingFailedEventArgs(MqttClientConnectResult? connectResult, Exception exception);
public MqttClientConnectResult? ConnectResult { get; }
public Exception Exception { get; }
public int Attempt { get; }
public TimeSpan? RetryDelay { get; }
```
</details>

<a id="api-mqttnet-rx-client-connectionextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ConnectionExtensions</code></summary>

```text
public static class ConnectionExtensions
extension(IObservable<IResilientMqttClient> client) { public IObservable<IResilientMqttClient> WhenReady(); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<IResilientMqttClient> WhenReady(); }
extension(IResilientMqttClient client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> ObserveApplicationMessageProcessed(); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> ObserveApplicationMessageReceived(); }
extension(IResilientMqttClient client) { public IObservableAsync<ApplicationMessageSkippedEventArgs> ObserveApplicationMessageSkipped(); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttClientConnectedEventArgs> ObserveConnected(); }
extension(IResilientMqttClient client) { public IObservableAsync<ConnectingFailedEventArgs> ObserveConnectingFailed(); }
extension(IResilientMqttClient client) { public IObservableAsync<EventArgs> ObserveConnectionStateChanged(); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttClientDisconnectedEventArgs> ObserveDisconnected(); }
extension(IResilientMqttClient client) { public IObservableAsync<InterceptingPublishMessageEventArgs> ObserveInterceptingPublishMessage(); }
extension(IResilientMqttClient client) { public IObservableAsync<ResilientProcessFailedEventArgs> ObserveSynchronizingSubscriptionsFailed(); }
extension(IResilientMqttClient client) { public IObservableAsync<SubscriptionsChangedEventArgs> ObserveSubscriptionsChanged(); }
```
</details>

<a id="api-mqttnet-rx-client-create"></a>
<details>
<summary><code>MQTTnet.Rx.Client.Create</code></summary>

```text
public static class Create
public static MqttClientFactory MqttFactory { get; }
public static void NewMqttFactory(MqttClientFactory mqttFactory);
public static IObservable<IMqttClient> MqttClient();
public static IObservable<IMqttClient> MqttClient(IMqttNetLogger logger);
public static IObservable<IMqttClient> MqttClient(IMqttClientAdapterFactory clientAdapterFactory);
public static IObservable<IMqttClient> MqttClient(IMqttNetLogger logger, IMqttClientAdapterFactory clientAdapterFactory);
public static IObservableAsync<IMqttClient> MqttClientSignal();
public static IObservableAsync<IMqttClient> MqttClientSignal(IMqttNetLogger logger);
public static IObservableAsync<IMqttClient> MqttClientSignal(IMqttClientAdapterFactory clientAdapterFactory);
public static IObservableAsync<IMqttClient> MqttClientSignal(IMqttNetLogger logger, IMqttClientAdapterFactory clientAdapterFactory);
public static IObservable<ILowLevelMqttClient> LowLevelMqttClient();
public static IObservable<ILowLevelMqttClient> LowLevelMqttClient(IMqttNetLogger logger);
public static IObservable<ILowLevelMqttClient> LowLevelMqttClient(IMqttClientAdapterFactory clientAdapterFactory);
public static IObservable<ILowLevelMqttClient> LowLevelMqttClient(IMqttNetLogger logger, IMqttClientAdapterFactory clientAdapterFactory);
public static IObservableAsync<ILowLevelMqttClient> LowLevelMqttClientSignal();
public static IObservableAsync<ILowLevelMqttClient> LowLevelMqttClientSignal(IMqttNetLogger logger);
public static IObservableAsync<ILowLevelMqttClient> LowLevelMqttClientSignal(IMqttClientAdapterFactory clientAdapterFactory);
public static IObservableAsync<ILowLevelMqttClient> LowLevelMqttClientSignal(IMqttNetLogger logger, IMqttClientAdapterFactory clientAdapterFactory);
public static IObservable<IResilientMqttClient> ResilientMqttClient();
public static IObservable<IResilientMqttClient> ResilientMqttClient(IMqttNetLogger logger);
public static IObservableAsync<IResilientMqttClient> ResilientMqttClientSignal();
public static IObservableAsync<IResilientMqttClient> ResilientMqttClientSignal(IMqttNetLogger logger);
public static IObservable<IMqttClient> WithClientOptions(IObservable<IMqttClient> client, Action<MqttClientOptionsBuilder> optionsBuilder);
public static IObservableAsync<IMqttClient> WithClientOptions(IObservableAsync<IMqttClient> client, Action<MqttClientOptionsBuilder> optionsBuilder);
public static IObservable<IMqttClient> WithClientOptions(IObservable<IMqttClient> client, MqttClientOptions options);
public static IObservableAsync<IMqttClient> WithClientOptions(IObservableAsync<IMqttClient> client, MqttClientOptions options);
public static ResilientMqttClientOptionsBuilder WithClientOptions(ResilientMqttClientOptionsBuilder builder, Action<MqttClientOptionsBuilder> clientBuilder);
public static IObservable<IResilientMqttClient> WithResilientClientOptions(IObservable<IResilientMqttClient> client, Action<ResilientMqttClientOptionsBuilder> optionsBuilder);
public static IObservableAsync<IResilientMqttClient> WithResilientClientOptions(IObservableAsync<IResilientMqttClient> client, Action<ResilientMqttClientOptionsBuilder> optionsBuilder);
public static ResilientMqttClientOptionsBuilder CreateResilientClientOptionsBuilder(MqttClientFactory factory);
```
</details>

<a id="api-mqttnet-rx-client-createextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.CreateExtensions</code></summary>

```text
public static class CreateExtensions
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WithClientOptions(Action<MqttClientOptionsBuilder> optionsBuilder); }
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WithClientOptions(MqttClientOptions options); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<IResilientMqttClient> WithResilientClientOptions(Action<ResilientMqttClientOptionsBuilder> optionsBuilder); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<IMqttClient> WithClientOptions(Action<MqttClientOptionsBuilder> optionsBuilder); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<IMqttClient> WithClientOptions(MqttClientOptions options); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<IResilientMqttClient> WithResilientClientOptions(Action<ResilientMqttClientOptionsBuilder> optionsBuilder); }
extension(MqttClientFactory factory) { public ResilientMqttClientOptionsBuilder CreateResilientClientOptionsBuilder(); }
extension(ResilientMqttClientOptionsBuilder builder) { public ResilientMqttClientOptionsBuilder WithClientOptions(Action<MqttClientOptionsBuilder> clientBuilder); }
```
</details>

<a id="api-mqttnet-rx-client-enhancedauthenticationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.EnhancedAuthenticationExtensions</code></summary>

```text
public static class EnhancedAuthenticationExtensions
extension(IMqttClient client) { public IObservable<RxUnit> Reauthenticate(byte[]? data); }
extension(IMqttClient client) { public IObservable<RxUnit> Reauthenticate(byte[]? data, string? reason); }
extension(IMqttClient client) { public IObservableAsync<RxUnit> ObserveReauthenticate(byte[]? data); }
extension(IMqttClient client) { public IObservableAsync<RxUnit> ObserveReauthenticate(byte[]? data, string? reason); }
extension(IObservable<IMqttClient> clients) { public IObservable<RxUnit> Reauthenticate(byte[]? data, string? reason); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<RxUnit> Reauthenticate(byte[]? data, string? reason); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithEnhancedAuthenticationHandler(Func<MqttEnhancedAuthenticationEventArgs, CancellationToken, Task> handler); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithEnhancedAuthentication(string method, byte[]? initialData, Func<MqttEnhancedAuthenticationEventArgs, CancellationToken, Task> handler); }
extension(MqttEnhancedAuthenticationEventArgs args) { public IObservable<RxUnit> Send(byte[] data); }
extension(MqttEnhancedAuthenticationEventArgs args) { public IObservable<RxUnit> Send(SendMqttEnhancedAuthenticationDataOptions options); }
extension(MqttEnhancedAuthenticationEventArgs args) { public IObservable<ReceiveMqttEnhancedAuthenticationDataResult> Receive(); }
extension(MqttEnhancedAuthenticationEventArgs args) { public IObservableAsync<RxUnit> ObserveSend(byte[] data); }
extension(MqttEnhancedAuthenticationEventArgs args) { public IObservableAsync<RxUnit> ObserveSend(SendMqttEnhancedAuthenticationDataOptions options); }
extension(MqttEnhancedAuthenticationEventArgs args) { public IObservableAsync<ReceiveMqttEnhancedAuthenticationDataResult> ObserveReceive(); }
```
</details>

<a id="api-mqttnet-rx-client-fileresilientmqttclientstorage"></a>
<details>
<summary><code>MQTTnet.Rx.Client.FileResilientMqttClientStorage</code></summary>

```text
public sealed class FileResilientMqttClientStorage : IResilientMqttClientStorage
public FileResilientMqttClientStorage(string filePath);
public string FilePath { get; }
public string? UnreadableFilePath { get; }
public Task<IList<ResilientMqttApplicationMessage>> LoadQueuedMessagesAsync();
public Task SaveQueuedMessagesAsync(IList<ResilientMqttApplicationMessage> messages);
```
</details>

<a id="api-mqttnet-rx-client-iresilientmqttclient"></a>
<details>
<summary><code>MQTTnet.Rx.Client.IResilientMqttClient</code></summary>

```text
public interface IResilientMqttClient : IDisposable
event EventHandler<ApplicationMessageProcessedEventArgs>? ApplicationMessageProcessedEvent;
event EventHandler<MqttApplicationMessageReceivedEventArgs>? ApplicationMessageReceivedEvent;
event EventHandler<ApplicationMessageSkippedEventArgs>? ApplicationMessageSkippedEvent;
event EventHandler<MqttClientConnectedEventArgs>? ConnectedEvent;
event EventHandler<ConnectingFailedEventArgs>? ConnectingFailedEvent;
event EventHandler<EventArgs>? ConnectionStateChangedEvent;
event EventHandler<MqttClientDisconnectedEventArgs>? DisconnectedEvent;
event EventHandler<ResilientProcessFailedEventArgs>? SynchronizingSubscriptionsFailedEvent;
event EventHandler<SubscriptionsChangedEventArgs>? SubscriptionsChangedEvent;
event EventHandler<InterceptingPublishMessageEventArgs>? InterceptingPublishMessageEvent;
event EventHandler<EventArgs>? PendingApplicationMessagesCountChangedEvent;
IObservable<ApplicationMessageProcessedEventArgs> ApplicationMessageProcessed { get; }
IObservableAsync<ApplicationMessageProcessedEventArgs> ApplicationMessageProcessedAsyncObservable { get; }
IObservable<MqttClientConnectedEventArgs> Connected { get; }
IObservableAsync<MqttClientConnectedEventArgs> ConnectedAsyncObservable { get; }
IObservable<MqttClientDisconnectedEventArgs> Disconnected { get; }
IObservableAsync<MqttClientDisconnectedEventArgs> DisconnectedAsyncObservable { get; }
IObservable<ConnectingFailedEventArgs> ConnectingFailed { get; }
IObservableAsync<ConnectingFailedEventArgs> ConnectingFailedAsyncObservable { get; }
IObservable<EventArgs> ConnectionStateChanged { get; }
IObservableAsync<EventArgs> ConnectionStateChangedAsyncObservable { get; }
IObservable<ResilientProcessFailedEventArgs> SynchronizingSubscriptionsFailed { get; }
IObservableAsync<ResilientProcessFailedEventArgs> SynchronizingSubscriptionsFailedAsyncObservable { get; }
IObservable<ApplicationMessageSkippedEventArgs> ApplicationMessageSkipped { get; }
IObservableAsync<ApplicationMessageSkippedEventArgs> ApplicationMessageSkippedAsyncObservable { get; }
IObservable<MqttApplicationMessageReceivedEventArgs> ApplicationMessageReceived { get; }
IObservableAsync<MqttApplicationMessageReceivedEventArgs> ApplicationMessageReceivedAsyncObservable { get; }
IObservable<InterceptingPublishMessageEventArgs> InterceptingPublishMessage { get; }
IObservableAsync<InterceptingPublishMessageEventArgs> InterceptingPublishMessageAsyncObservable { get; }
IMqttClient InternalClient { get; }
bool IsConnected { get; }
bool IsStarted { get; }
ResilientMqttClientOptions? Options { get; }
int PendingApplicationMessagesCount { get; }
IDisposable RegisterApplicationMessageProcessedHandler(Func<ApplicationMessageProcessedEventArgs, CancellationToken, ValueTask> handler);
IDisposable RegisterApplicationMessageReceivedHandler(Func<MqttApplicationMessageReceivedEventArgs, CancellationToken, ValueTask> handler);
IDisposable RegisterApplicationMessageSkippedHandler(Func<ApplicationMessageSkippedEventArgs, CancellationToken, ValueTask> handler);
IDisposable RegisterConnectedHandler(Func<MqttClientConnectedEventArgs, CancellationToken, ValueTask> handler);
IDisposable RegisterConnectingFailedHandler(Func<ConnectingFailedEventArgs, CancellationToken, ValueTask> handler);
IDisposable RegisterConnectionStateChangedHandler(Func<EventArgs, CancellationToken, ValueTask> handler);
IDisposable RegisterDisconnectedHandler(Func<MqttClientDisconnectedEventArgs, CancellationToken, ValueTask> handler);
IDisposable RegisterSynchronizingSubscriptionsFailedHandler(Func<ResilientProcessFailedEventArgs, CancellationToken, ValueTask> handler);
IDisposable RegisterSubscriptionsChangedHandler(Func<SubscriptionsChangedEventArgs, CancellationToken, ValueTask> handler);
Task EnqueueAsync(MqttApplicationMessage applicationMessage);
Task EnqueueAsync(ResilientMqttApplicationMessage applicationMessage);
Task EnqueueAsync(MqttApplicationMessage applicationMessage, CancellationToken cancellationToken);
Task EnqueueAsync(ResilientMqttApplicationMessage applicationMessage, CancellationToken cancellationToken);
Task PingAsync();
Task PingAsync(CancellationToken cancellationToken);
Task StartAsync(ResilientMqttClientOptions options);
Task StartAsync(ResilientMqttClientOptions options, CancellationToken cancellationToken);
Task StopAsync();
Task StopAsync(bool cleanDisconnect);
Task StopAsync(bool cleanDisconnect, CancellationToken cancellationToken);
Task StopAsync(MqttClientDisconnectOptions options);
Task StopAsync(MqttClientDisconnectOptions options, CancellationToken cancellationToken);
Task SubscribeAsync(IEnumerable<MqttTopicFilter> topicFilters);
Task SubscribeAsync(IEnumerable<MqttTopicFilter> topicFilters, CancellationToken cancellationToken);
Task SubscribeAsync(MqttClientSubscribeOptions options);
Task SubscribeAsync(MqttClientSubscribeOptions options, CancellationToken cancellationToken);
Task UnsubscribeAsync(IEnumerable<string> topics);
Task UnsubscribeAsync(IEnumerable<string> topics, CancellationToken cancellationToken);
Task UnsubscribeAsync(MqttClientUnsubscribeOptions options);
Task UnsubscribeAsync(MqttClientUnsubscribeOptions options, CancellationToken cancellationToken);
IDisposable RegisterInterceptingPublishMessageHandler(Func<InterceptingPublishMessageEventArgs, CancellationToken, ValueTask> handler);
```
</details>

<a id="api-mqttnet-rx-client-iresilientmqttclientstorage"></a>
<details>
<summary><code>MQTTnet.Rx.Client.IResilientMqttClientStorage</code></summary>

```text
public interface IResilientMqttClientStorage
Task SaveQueuedMessagesAsync(IList<ResilientMqttApplicationMessage> messages);
Task<IList<ResilientMqttApplicationMessage>> LoadQueuedMessagesAsync();
```
</details>

<a id="api-mqttnet-rx-client-inmemoryresilientmqttclientstorage"></a>
<details>
<summary><code>MQTTnet.Rx.Client.InMemoryResilientMqttClientStorage</code></summary>

```text
public sealed class InMemoryResilientMqttClientStorage : IResilientMqttClientStorage
public int Count { get; }
public Task<IList<ResilientMqttApplicationMessage>> LoadQueuedMessagesAsync();
public Task SaveQueuedMessagesAsync(IList<ResilientMqttApplicationMessage> messages);
```
</details>

<a id="api-mqttnet-rx-client-interceptingpublishmessageeventargs"></a>
<details>
<summary><code>MQTTnet.Rx.Client.InterceptingPublishMessageEventArgs</code></summary>

```text
public sealed class InterceptingPublishMessageEventArgs(ResilientMqttApplicationMessage applicationMessage) : EventArgs
public ResilientMqttApplicationMessage ApplicationMessage { get; }
public bool AcceptPublish { get; set; } = true;
```
</details>

<a id="api-mqttnet-rx-client-lastwillextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.LastWillExtensions</code></summary>

```text
public static class LastWillExtensions
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWill(string topic, string payload); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWill(string topic, string payload, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWill(string topic, byte[] payload); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWill(string topic, byte[] payload, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { [RequiresUnreferencedCode] [RequiresDynamicCode] public MqttClientOptionsBuilder WithLastWillJson<T>(string topic, T payload); }
extension(MqttClientOptionsBuilder builder) { [RequiresUnreferencedCode] [RequiresDynamicCode] public MqttClientOptionsBuilder WithLastWillJson<T>(string topic, T payload, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { [RequiresUnreferencedCode] [RequiresDynamicCode] public MqttClientOptionsBuilder WithLastWillJson<T>(string topic, T payload, MqttQualityOfServiceLevel qos, bool retain); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithPresenceLastWill(string statusTopic); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithPresenceLastWill(string statusTopic, string offlineMessage); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithPresenceLastWillJson(string statusTopic, string clientId); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithPresenceLastWillJson(string statusTopic, string clientId, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithDelayedLastWill(string topic, string payload, in TimeSpan delay); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithDelayedLastWill(string topic, string payload, in TimeSpan delay, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillMetadata(string topic, string payload, string contentType); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillMetadata(string topic, string payload, string contentType, byte[]? correlationData); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillMetadata(string topic, string payload, string contentType, byte[]? correlationData, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, string> userProperties); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, string> userProperties, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, ArraySegment<byte>> userProperties); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, ArraySegment<byte>> userProperties, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, ReadOnlyMemory<byte>> userProperties); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, ReadOnlyMemory<byte>> userProperties, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWill(string topic, string payload, MqttQualityOfServiceLevel qos, bool retain); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWill(string topic, byte[] payload, MqttQualityOfServiceLevel qos, bool retain); }
extension(MqttClientOptionsBuilder builder) { [RequiresUnreferencedCode] [RequiresDynamicCode] public MqttClientOptionsBuilder WithLastWillJson<T>(string topic, T payload, MqttQualityOfServiceLevel qos, bool retain, JsonSerializerOptions? options); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithPresenceLastWill(string statusTopic, string offlineMessage, MqttQualityOfServiceLevel qos); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithPresenceLastWillJson(string statusTopic, string clientId, MqttQualityOfServiceLevel qos, TimeProvider timeProvider); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithDelayedLastWill(string topic, string payload, in TimeSpan delay, MqttQualityOfServiceLevel qos, bool retain); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillMetadata(string topic, string payload, string contentType, byte[]? correlationData, MqttQualityOfServiceLevel qos, bool retain); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, string> userProperties, MqttQualityOfServiceLevel qos, bool retain); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, ArraySegment<byte>> userProperties, MqttQualityOfServiceLevel qos, bool retain); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillUserProperties(string topic, string payload, IDictionary<string, ReadOnlyMemory<byte>> userProperties, MqttQualityOfServiceLevel qos, bool retain); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWill(MqttApplicationMessage message); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWill(MqttApplicationMessage message, in TimeSpan delay); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillExpiry(in TimeSpan expiry); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillResponseTopic(string responseTopic); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillPayloadFormat(MqttPayloadFormatIndicator payloadFormat); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillJson<T>(string topic, T payload, JsonTypeInfo<T> jsonTypeInfo); }
extension(MqttClientOptionsBuilder builder) { public MqttClientOptionsBuilder WithLastWillJson<T>(string topic, T payload, JsonTypeInfo<T> jsonTypeInfo, MqttQualityOfServiceLevel qos, bool retain); }
```
</details>

<a id="api-mqttnet-rx-client-linq-igroupedobservable"></a>
<details>
<summary><code>MQTTnet.Rx.Client.Linq.IGroupedObservable</code></summary>

```text
public interface IGroupedObservable<out TKey, out TElement> : IObservable<TElement>
TKey Key { get; }
```
</details>

<a id="api-mqttnet-rx-client-lowlevelmqttclientoperationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.LowLevelMqttClientOperationExtensions</code></summary>

```text
public static class LowLevelMqttClientOperationExtensions
extension(ILowLevelMqttClient client) { public LowLevelMqttClientProperties Properties(); }
extension(ILowLevelMqttClient client) { public IObservable<T> Property<T>(Func<ILowLevelMqttClient, T> selector); }
extension(ILowLevelMqttClient client) { public IObservableAsync<T> ObserveProperty<T>(Func<ILowLevelMqttClient, T> selector); }
extension(ILowLevelMqttClient client) { public IObservable<LowLevelMqttClientProperties> PropertySnapshots(); }
extension(ILowLevelMqttClient client) { public IObservableAsync<LowLevelMqttClientProperties> ObservePropertySnapshots(); }
extension(ILowLevelMqttClient client) { public IObservable<bool> IsConnectedValue(); }
extension(ILowLevelMqttClient client) { public IObservableAsync<bool> ObserveIsConnected(); }
extension(ILowLevelMqttClient client) { public IObservable<InspectMqttPacketEventArgs> InspectPacket(); }
extension(ILowLevelMqttClient client) { public IObservableAsync<InspectMqttPacketEventArgs> ObserveInspectPacket(); }
extension(ILowLevelMqttClient client) { public IObservable<RxVoid> Connect(MqttClientOptions options); }
extension(ILowLevelMqttClient client) { public IObservableAsync<RxVoid> ObserveConnect(MqttClientOptions options); }
extension(ILowLevelMqttClient client) { public IObservable<RxVoid> Disconnect(); }
extension(ILowLevelMqttClient client) { public IObservableAsync<RxVoid> ObserveDisconnect(); }
extension(ILowLevelMqttClient client) { public IObservable<MqttPacket> Receive(); }
extension(ILowLevelMqttClient client) { public IObservableAsync<MqttPacket> ObserveReceive(); }
extension(ILowLevelMqttClient client) { public IObservable<RxVoid> Send(MqttPacket packet); }
extension(ILowLevelMqttClient client) { public IObservableAsync<RxVoid> ObserveSend(MqttPacket packet); }
```
</details>

<a id="api-mqttnet-rx-client-lowlevelmqttclientproperties"></a>
<details>
<summary><code>MQTTnet.Rx.Client.LowLevelMqttClientProperties</code></summary>

```text
public sealed record LowLevelMqttClientProperties(bool IsConnected)
```
</details>

<a id="api-mqttnet-rx-client-memoryefficient-bufferpool"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MemoryEfficient.BufferPool</code></summary>

```text
public static class BufferPool
public static int DefaultBufferSize { get; }
public static byte[] Rent();
public static byte[] Rent(int minimumLength);
public static void Return(byte[]? array);
public static void Return(byte[]? array, bool clearArray);
public static BufferScope RentScope();
public static BufferScope RentScope(int minimumLength);
public static byte[] ToArray(in ReadOnlySequence<byte> sequence);
public static byte[] CopyToRented(in ReadOnlySequence<byte> sequence, out int bytesWritten);
```
</details>

<a id="api-mqttnet-rx-client-memoryefficient-bufferscope"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MemoryEfficient.BufferScope</code></summary>

```text
public readonly record struct BufferScope : IDisposable
public BufferScope();
public BufferScope(int minimumLength);
public byte[] Buffer { get; }
public Span<byte> Span { get; }
public Memory<byte> Memory { get; }
public void Dispose();
```
</details>

<a id="api-mqttnet-rx-client-memoryefficient-lowallocextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MemoryEfficient.LowAllocExtensions</code></summary>

```text
public static class LowAllocExtensions
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<(byte[] Buffer, int Length, Action ReturnBuffer)> ToPooledPayload(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<int> GetPayloadLength(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<byte[]> ToPayloadArray(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<string> ToUtf8StringLowAlloc(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<string> ToUtf8StringLowAlloc(int maxStackSize); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<TResult> BatchProcess<TResult>(TimeSpan timeSpan, Func<IList<MqttApplicationMessageReceivedEventArgs>, TResult> batchProcessor); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<TResult> BatchProcess<TResult>(TimeSpan timeSpan, Func<IList<MqttApplicationMessageReceivedEventArgs>, TResult> batchProcessor, IScheduler? scheduler); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<TResult> BatchProcess<TResult>(int count, Func<IList<MqttApplicationMessageReceivedEventArgs>, TResult> batchProcessor); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> ThrottleMessages(TimeSpan dueTime); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> ThrottleMessages(TimeSpan dueTime, IScheduler? scheduler); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> SampleMessages(TimeSpan interval); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> SampleMessages(TimeSpan interval, IScheduler? scheduler); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<RxLinq.IGroupedObservable<string, MqttApplicationMessageReceivedEventArgs>> GroupByTopic(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereTopicStartsWith(string topicPrefix); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereTopicEndsWith(string topicSuffix); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> ObserveOnThreadPool(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WithBackPressureDrop(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WithBackPressureDrop(Action<MqttApplicationMessageReceivedEventArgs>? onDrop); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WithBackPressureQueue(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WithBackPressureQueue(int maxQueueSize); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WithBackPressureQueue(int maxQueueSize, Action<MqttApplicationMessageReceivedEventArgs>? onOverflow); }
```
</details>

<a id="api-mqttnet-rx-client-memoryefficient-observableasyncbridgeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MemoryEfficient.ObservableAsyncBridgeExtensions</code></summary>

```text
public static class ObservableAsyncBridgeExtensions
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<(byte[] Buffer, int Length, Action ReturnBuffer)> ToPooledPayload(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<int> GetPayloadLength(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<byte[]> ToPayloadArray(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<string> ToUtf8StringLowAlloc(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<string> ToUtf8StringLowAlloc(int maxStackSize); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<TResult> BatchProcess<TResult>(TimeSpan timeSpan, Func<IList<MqttApplicationMessageReceivedEventArgs>, TResult> batchProcessor); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<TResult> BatchProcess<TResult>(TimeSpan timeSpan, Func<IList<MqttApplicationMessageReceivedEventArgs>, TResult> batchProcessor, IScheduler? scheduler); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<TResult> BatchProcess<TResult>(int count, Func<IList<MqttApplicationMessageReceivedEventArgs>, TResult> batchProcessor); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> ThrottleMessages(TimeSpan dueTime); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> ThrottleMessages(TimeSpan dueTime, IScheduler? scheduler); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SampleMessages(TimeSpan interval); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SampleMessages(TimeSpan interval, IScheduler? scheduler); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<RxLinq.IGroupedObservable<string, MqttApplicationMessageReceivedEventArgs>> GroupByTopic(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereTopicStartsWith(string topicPrefix); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereTopicEndsWith(string topicSuffix); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> ObserveOnThreadPool(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WithBackPressureDrop(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WithBackPressureDrop(Action<MqttApplicationMessageReceivedEventArgs>? onDrop); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WithBackPressureQueue(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WithBackPressureQueue(int maxQueueSize); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WithBackPressureQueue(Action<MqttApplicationMessageReceivedEventArgs>? onOverflow); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WithBackPressureQueue(int maxQueueSize, Action<MqttApplicationMessageReceivedEventArgs>? onOverflow); }
```
</details>

<a id="api-mqttnet-rx-client-memoryefficient-spanparser"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MemoryEfficient.SpanParser</code></summary>

```text
public delegate T SpanParser<out T>(ReadOnlySpan<byte> data);
```
</details>

<a id="api-mqttnet-rx-client-mqttacknowledgeresult"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttAcknowledgeResult</code></summary>

```text
public sealed record MqttAcknowledgeResult(MqttApplicationMessageReceivedEventArgs Message, bool IsAcknowledged, Exception? Error)
```
</details>

<a id="api-mqttnet-rx-client-mqttapplicationmessagepublishingextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttApplicationMessagePublishingExtensions</code></summary>

```text
public static class MqttApplicationMessagePublishingExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<MqttApplicationMessage> messages); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMessage(IObservable<MqttApplicationMessage> messages); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<MqttApplicationMessage> messages); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMessage(IObservableAsync<MqttApplicationMessage> messages); }
```
</details>

<a id="api-mqttnet-rx-client-mqttcapabilityviolation"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttCapabilityViolation</code></summary>

```text
public sealed record MqttCapabilityViolation(MqttServerCapability Capability, string Detail)
```
</details>

<a id="api-mqttnet-rx-client-mqttclientasyncautoreconnectextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttClientAsyncAutoReconnectExtensions</code></summary>

```text
public static class MqttClientAsyncAutoReconnectExtensions
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<IMqttClient> WithAutoReconnect(); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<IMqttClient> WithAutoReconnect(TimeSpan? reconnectDelay); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<IMqttClient> WithAutoReconnect(TimeSpan? reconnectDelay, int maxReconnectAttempts); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<IMqttClient> WithAutoReconnect(MqttReconnectPolicy policy); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<IMqttClient> WithAutoReconnect(MqttReconnectPolicy policy, TimeProvider timeProvider); }
```
</details>

<a id="api-mqttnet-rx-client-mqttclientconnectrejectedexception"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttClientConnectRejectedException</code></summary>

```text
public sealed class MqttClientConnectRejectedException : MqttCommunicationException
public MqttClientConnectRejectedException();
public MqttClientConnectRejectedException(string message);
public MqttClientConnectRejectedException(string message, Exception innerException);
public MqttClientConnectRejectedException(MqttClientConnectResult connectResult);
public MqttClientConnectResult? ConnectResult { get; }
```
</details>

<a id="api-mqttnet-rx-client-mqttclientextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttClientExtensions</code></summary>

```text
public static class MqttClientExtensions
extension(IMqttClient client) { public IObservable<MqttApplicationMessageReceivedEventArgs> ApplicationMessageReceived(); }
extension(IMqttClient client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> ObserveApplicationMessageReceived(); }
extension(IMqttClient client) { public IObservable<MqttClientConnectedEventArgs> Connected(); }
extension(IMqttClient client) { public IObservableAsync<MqttClientConnectedEventArgs> ObserveConnected(); }
extension(IMqttClient client) { public IObservable<MqttClientConnectingEventArgs> Connecting(); }
extension(IMqttClient client) { public IObservableAsync<MqttClientConnectingEventArgs> ObserveConnecting(); }
extension(IMqttClient client) { public IObservable<MqttClientDisconnectedEventArgs> Disconnected(); }
extension(IMqttClient client) { public IObservableAsync<MqttClientDisconnectedEventArgs> ObserveDisconnected(); }
extension(IMqttClient client) { public IObservable<InspectMqttPacketEventArgs> InspectPacket(); }
extension(IMqttClient client) { public IObservableAsync<InspectMqttPacketEventArgs> ObserveInspectPacket(); }
```
</details>

<a id="api-mqttnet-rx-client-mqttclientoperationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttClientOperationExtensions</code></summary>

```text
public static class MqttClientOperationExtensions
extension(IMqttClient client) { public IObservable<MqttClientConnectResult> Connect(MqttClientOptions options); }
extension(IMqttClient client) { public IObservable<MqttClientConnectResult> Connect(Action<MqttClientOptionsBuilder> configure); }
extension(IMqttClient client) { public IObservableAsync<MqttClientConnectResult> ObserveConnect(MqttClientOptions options); }
extension(IMqttClient client) { public IObservableAsync<MqttClientConnectResult> ObserveConnect(Action<MqttClientOptionsBuilder> configure); }
extension(IMqttClient client) { public IObservable<RxUnit> Disconnect(MqttClientDisconnectOptions options); }
extension(IMqttClient client) { public IObservable<RxUnit> Disconnect(Action<MqttClientDisconnectOptionsBuilder> configure); }
extension(IMqttClient client) { public IObservableAsync<RxUnit> ObserveDisconnect(MqttClientDisconnectOptions options); }
extension(IMqttClient client) { public IObservableAsync<RxUnit> ObserveDisconnect(Action<MqttClientDisconnectOptionsBuilder> configure); }
extension(IMqttClient client) { public IObservable<RxUnit> Ping(); }
extension(IMqttClient client) { public IObservableAsync<RxUnit> ObservePing(); }
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> Publish(MqttApplicationMessage message); }
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> Publish(Action<MqttApplicationMessageBuilder> configure); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublish(MqttApplicationMessage message); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublish(Action<MqttApplicationMessageBuilder> configure); }
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> PublishBinary(string topic, IEnumerable<byte>? payload, MqttQualityOfServiceLevel qualityOfServiceLevel, bool retain); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublishBinary(string topic, IEnumerable<byte>? payload, MqttQualityOfServiceLevel qualityOfServiceLevel, bool retain); }
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> PublishSequence(string topic, ReadOnlySequence<byte> payload, MqttQualityOfServiceLevel qualityOfServiceLevel, bool retain); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublishSequence(string topic, ReadOnlySequence<byte> payload, MqttQualityOfServiceLevel qualityOfServiceLevel, bool retain); }
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> PublishString(string topic, string? payload, MqttQualityOfServiceLevel qualityOfServiceLevel, bool retain); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublishString(string topic, string? payload, MqttQualityOfServiceLevel qualityOfServiceLevel, bool retain); }
extension(IMqttClient client) { public IObservable<RxUnit> Reconnect(); }
extension(IMqttClient client) { public IObservableAsync<RxUnit> ObserveReconnect(); }
extension(IMqttClient client) { public IObservable<RxUnit> SendEnhancedAuthenticationExchangeData(MqttEnhancedAuthenticationExchangeData data); }
extension(IMqttClient client) { public IObservableAsync<RxUnit> ObserveSendEnhancedAuthenticationExchangeData(MqttEnhancedAuthenticationExchangeData data); }
extension(IMqttClient client) { public IObservable<MqttClientSubscribeResult> Subscribe(MqttClientSubscribeOptions options); }
extension(IMqttClient client) { public IObservable<MqttClientSubscribeResult> Subscribe(Action<MqttClientSubscribeOptionsBuilder> configure); }
extension(IMqttClient client) { public IObservableAsync<MqttClientSubscribeResult> ObserveSubscribe(MqttClientSubscribeOptions options); }
extension(IMqttClient client) { public IObservableAsync<MqttClientSubscribeResult> ObserveSubscribe(Action<MqttClientSubscribeOptionsBuilder> configure); }
extension(IMqttClient client) { public IObservable<bool> TryDisconnect(); }
extension(IMqttClient client) { public IObservable<bool> TryDisconnect(MqttClientDisconnectOptionsReason reason, string? reasonString); }
extension(IMqttClient client) { public IObservableAsync<bool> ObserveTryDisconnect(); }
extension(IMqttClient client) { public IObservableAsync<bool> ObserveTryDisconnect(MqttClientDisconnectOptionsReason reason, string? reasonString); }
extension(IMqttClient client) { public IObservable<bool> TryPing(); }
extension(IMqttClient client) { public IObservableAsync<bool> ObserveTryPing(); }
extension(IMqttClient client) { public IObservable<MqttClientUnsubscribeResult> Unsubscribe(MqttClientUnsubscribeOptions options); }
extension(IMqttClient client) { public IObservable<MqttClientUnsubscribeResult> Unsubscribe(Action<MqttClientUnsubscribeOptionsBuilder> configure); }
extension(IMqttClient client) { public IObservableAsync<MqttClientUnsubscribeResult> ObserveUnsubscribe(MqttClientUnsubscribeOptions options); }
extension(IMqttClient client) { public IObservableAsync<MqttClientUnsubscribeResult> ObserveUnsubscribe(Action<MqttClientUnsubscribeOptionsBuilder> configure); }
```
</details>

<a id="api-mqttnet-rx-client-mqttclientoptionsextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttClientOptionsExtensions</code></summary>

```text
public static class MqttClientOptionsExtensions
extension(MqttClientOptions options) { public MqttClientOptions WithFeatureValidation(bool isEnabled); }
extension(MqttClientOptions options) { public MqttClientOptions WithWriterBuffer(int initialSize, int maximumSize); }
```
</details>

<a id="api-mqttnet-rx-client-mqttclientproperties"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttClientProperties</code></summary>

```text
public sealed record MqttClientProperties(bool IsConnected, MqttClientOptions? Options)
```
</details>

<a id="api-mqttnet-rx-client-mqttclientpropertyextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttClientPropertyExtensions</code></summary>

```text
public static class MqttClientPropertyExtensions
extension(IMqttClient client) { public MqttClientProperties Properties(); }
extension(IMqttClient client) { public IObservable<T> Property<T>(Func<IMqttClient, T> selector); }
extension(IMqttClient client) { public IObservableAsync<T> ObserveProperty<T>(Func<IMqttClient, T> selector); }
extension(IMqttClient client) { public IObservable<MqttClientProperties> PropertySnapshots(); }
extension(IMqttClient client) { public IObservableAsync<MqttClientProperties> ObservePropertySnapshots(); }
extension(IMqttClient client) { public IObservable<bool> IsConnectedValue(); }
extension(IMqttClient client) { public IObservableAsync<bool> ObserveIsConnected(); }
extension(IMqttClient client) { public IObservable<MqttClientOptions?> OptionsSnapshot(); }
extension(IMqttClient client) { public IObservableAsync<MqttClientOptions?> ObserveOptionsSnapshot(); }
```
</details>

<a id="api-mqttnet-rx-client-mqttclientsequenceoperationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttClientSequenceOperationExtensions</code></summary>

```text
public static class MqttClientSequenceOperationExtensions
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientConnectResult> Connect(MqttClientOptions options); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientConnectResult> Connect(Action<MqttClientOptionsBuilder> configure); }
extension(IObservable<IMqttClient> clients) { public IObservable<RxUnit> Disconnect(MqttClientDisconnectOptions options); }
extension(IObservable<IMqttClient> clients) { public IObservable<RxUnit> Disconnect(Action<MqttClientDisconnectOptionsBuilder> configure); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientPublishResult> Publish(MqttApplicationMessage message); }
extension(IObservable<IMqttClient> clients) { public IObservable<RxUnit> SendEnhancedAuthenticationExchangeData(MqttEnhancedAuthenticationExchangeData data); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientSubscribeResult> Subscribe(MqttClientSubscribeOptions options); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientSubscribeResult> Subscribe(Action<MqttClientSubscribeOptionsBuilder> configure); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientUnsubscribeResult> Unsubscribe(MqttClientUnsubscribeOptions options); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientUnsubscribeResult> Unsubscribe(Action<MqttClientUnsubscribeOptionsBuilder> configure); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientConnectResult> Connect(MqttClientOptions options); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientConnectResult> Connect(Action<MqttClientOptionsBuilder> configure); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<RxUnit> Disconnect(MqttClientDisconnectOptions options); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<RxUnit> Disconnect(Action<MqttClientDisconnectOptionsBuilder> configure); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientPublishResult> Publish(MqttApplicationMessage message); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<RxUnit> SendEnhancedAuthenticationExchangeData(MqttEnhancedAuthenticationExchangeData data); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientSubscribeResult> Subscribe(MqttClientSubscribeOptions options); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientSubscribeResult> Subscribe(Action<MqttClientSubscribeOptionsBuilder> configure); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientUnsubscribeResult> Unsubscribe(MqttClientUnsubscribeOptions options); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientUnsubscribeResult> Unsubscribe(Action<MqttClientUnsubscribeOptionsBuilder> configure); }
```
</details>

<a id="api-mqttnet-rx-client-mqttnetloggerextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttNetLoggerExtensions</code></summary>

```text
public static class MqttNetLoggerExtensions
extension(MqttNetEventLogger logger) { public IObservable<MqttNetLogMessage> LogMessages(); }
extension(MqttNetEventLogger logger) { public IObservable<MqttNetLogMessage> LogMessages(MqttNetLogLevel minimumLevel); }
extension(MqttNetEventLogger logger) { public IObservableAsync<MqttNetLogMessage> ObserveLogMessages(); }
extension(MqttNetEventLogger logger) { public IObservableAsync<MqttNetLogMessage> ObserveLogMessages(MqttNetLogLevel minimumLevel); }
```
</details>

<a id="api-mqttnet-rx-client-mqttpackettrace"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttPacketTrace</code></summary>

```text
public sealed record MqttPacketTrace(DateTimeOffset Timestamp, MqttPacketFlowDirection Direction, MqttControlPacketType PacketType, string Name, ushort? PacketIdentifier, int Length, MqttPacket? Packet, ReadOnlyMemory<byte> Raw, Exception? DecodeError)
public string Describe();
public string Describe(bool includeCredentials);
public override string ToString();
```
</details>

<a id="api-mqttnet-rx-client-mqttpackettraceextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttPacketTraceExtensions</code></summary>

```text
public static class MqttPacketTraceExtensions
extension(IMqttClient client) { public IObservable<MqttPacketTrace> TracePackets(); }
extension(IMqttClient client) { public IObservable<MqttPacketTrace> TracePackets(MqttPacketTraceOptions options); }
extension(IMqttClient client) { public IObservableAsync<MqttPacketTrace> ObserveTracePackets(); }
extension(IMqttClient client) { public IObservableAsync<MqttPacketTrace> ObserveTracePackets(MqttPacketTraceOptions options); }
extension(IObservable<InspectMqttPacketEventArgs> source) { public IObservable<MqttPacketTrace> DecodePackets(); }
extension(IObservable<InspectMqttPacketEventArgs> source) { public IObservable<MqttPacketTrace> DecodePackets(MqttProtocolVersion protocolVersion); }
extension(IObservable<InspectMqttPacketEventArgs> source) { public IObservable<MqttPacketTrace> DecodePackets(MqttPacketTraceOptions options); }
extension(IObservable<MqttPacketTrace> source) { public IObservable<MqttPacketTrace> WherePacketType(params MqttControlPacketType[] packetTypes); }
extension(IObservableAsync<InspectMqttPacketEventArgs> source) { public IObservableAsync<MqttPacketTrace> DecodePackets(); }
extension(IObservableAsync<InspectMqttPacketEventArgs> source) { public IObservableAsync<MqttPacketTrace> DecodePackets(MqttProtocolVersion protocolVersion); }
extension(IObservableAsync<InspectMqttPacketEventArgs> source) { public IObservableAsync<MqttPacketTrace> DecodePackets(MqttPacketTraceOptions options); }
extension(IObservableAsync<MqttPacketTrace> source) { public IObservableAsync<MqttPacketTrace> WherePacketType(params MqttControlPacketType[] packetTypes); }
extension(InspectMqttPacketEventArgs args) { public MqttPacketTrace ToPacketTrace(); }
extension(InspectMqttPacketEventArgs args) { public MqttPacketTrace ToPacketTrace(MqttPacketTraceOptions options); }
```
</details>

<a id="api-mqttnet-rx-client-mqttpackettraceoptions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttPacketTraceOptions</code></summary>

```text
public sealed record MqttPacketTraceOptions
public static MqttPacketTraceOptions Default { get; }
public MqttProtocolVersion ProtocolVersion { get; init; } = MqttProtocolVersion.V500;
public bool RedactCredentials { get; init; }
public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
```
</details>

<a id="api-mqttnet-rx-client-mqttpayloadencoding"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttPayloadEncoding</code></summary>

```text
public static class MqttPayloadEncoding
public static byte[] BuildBytes(string value, PayloadFormat format);
```
</details>

<a id="api-mqttnet-rx-client-mqttpendingmessagesoverflowstrategy"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttPendingMessagesOverflowStrategy</code></summary>

```text
public enum MqttPendingMessagesOverflowStrategy
DropOldestQueuedMessage = 0
DropNewMessage = 1
```
</details>

<a id="api-mqttnet-rx-client-mqttpublishrejectedexception"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttPublishRejectedException</code></summary>

```text
public sealed class MqttPublishRejectedException : MqttCommunicationException
public MqttPublishRejectedException();
public MqttPublishRejectedException(string message);
public MqttPublishRejectedException(string message, Exception innerException);
public MqttPublishRejectedException(MqttClientPublishResult publishResult);
public MqttClientPublishResult? PublishResult { get; }
```
</details>

<a id="api-mqttnet-rx-client-mqttreconnectcontext"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttReconnectContext</code></summary>

```text
public sealed record MqttReconnectContext(int Attempt, Exception? Exception, MqttClientConnectResultCode? ResultCode)
public bool IsPermanentFailure { get; }
```
</details>

<a id="api-mqttnet-rx-client-mqttreconnectpolicy"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttReconnectPolicy</code></summary>

```text
public sealed record MqttReconnectPolicy(TimeSpan InitialDelay, TimeSpan MaximumDelay, double Multiplier, double JitterFactor, int MaxAttempts)
public Func<MqttReconnectContext, bool>? ShouldRetry { get; init; }
public static MqttReconnectPolicy Fixed(TimeSpan delay, int maxAttempts);
public static MqttReconnectPolicy Exponential(TimeSpan initialDelay, TimeSpan maximumDelay, int maxAttempts);
public TimeSpan GetDelay(int attempt);
public bool AllowsRetry(MqttReconnectContext context);
```
</details>

<a id="api-mqttnet-rx-client-mqttrequestoptions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttRequestOptions</code></summary>

```text
public sealed record MqttRequestOptions
public static MqttRequestOptions Default { get; }
public string? ResponseTopic { get; init; }
public string ResponseTopicPrefix { get; init; } = "mqttnet-rx/response";
public TimeSpan Timeout { get; init; }
public MqttQualityOfServiceLevel ResponseQualityOfServiceLevel { get; init; } = MqttQualityOfServiceLevel.AtLeastOnce;
public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
```
</details>

<a id="api-mqttnet-rx-client-mqttrequestresponseextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttRequestResponseExtensions</code></summary>

```text
public static class MqttRequestResponseExtensions
extension(IMqttClient client) { public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request); }
extension(IMqttClient client) { public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options); }
extension(IMqttClient client) { public IObservable<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler); }
extension(IMqttClient client) { public IObservable<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttClient client) { public IObservableAsync<MqttApplicationMessage> ObserveRequest(MqttApplicationMessage request); }
extension(IMqttClient client) { public IObservableAsync<MqttApplicationMessage> ObserveRequest(MqttApplicationMessage request, MqttRequestOptions options); }
extension(IMqttClient client) { public IObservableAsync<MqttRespondResult> ObserveRespond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler); }
extension(IMqttClient client) { public IObservableAsync<MqttRespondResult> ObserveRespond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttApplicationMessage> Request(MqttApplicationMessage request); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
```
</details>

<a id="api-mqttnet-rx-client-mqttrespondresult"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttRespondResult</code></summary>

```text
public sealed record MqttRespondResult(MqttApplicationMessage Request, MqttApplicationMessage? Response, MqttClientPublishResult? PublishResult, Exception? Error)
public bool IsSuccess { get; }
```
</details>

<a id="api-mqttnet-rx-client-mqttservercapabilities"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttServerCapabilities</code></summary>

```text
public sealed record MqttServerCapabilities
public bool IsMqtt5 { get; init; }
public bool IsSessionPresent { get; init; }
public MqttQualityOfServiceLevel MaximumQoS { get; init; } = MqttQualityOfServiceLevel.ExactlyOnce;
public bool RetainAvailable { get; init; } = true;
public bool WildcardSubscriptionAvailable { get; init; } = true;
public bool SharedSubscriptionAvailable { get; init; } = true;
public bool SubscriptionIdentifiersAvailable { get; init; }
public uint? MaximumPacketSize { get; init; }
public ushort ReceiveMaximum { get; init; } = ushort.MaxValue;
public ushort TopicAliasMaximum { get; init; }
public TimeSpan? ServerKeepAlive { get; init; }
public uint? SessionExpiryInterval { get; init; }
public string? AssignedClientIdentifier { get; init; }
public string? ResponseInformation { get; init; }
public string? ServerReference { get; init; }
public static MqttServerCapabilities From(MqttClientConnectResult result);
public IReadOnlyList<MqttCapabilityViolation> Validate(MqttApplicationMessage message);
public IReadOnlyList<MqttCapabilityViolation> Validate(MqttClientSubscribeOptions options);
```
</details>

<a id="api-mqttnet-rx-client-mqttservercapabilitiesextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttServerCapabilitiesExtensions</code></summary>

```text
public static class MqttServerCapabilitiesExtensions
extension(IMqttClient client) { public IObservable<MqttServerCapabilities> ServerCapabilities(); }
extension(IMqttClient client) { public IObservableAsync<MqttServerCapabilities> ObserveServerCapabilities(); }
extension(IMqttClient client) { public IMqttClient UseServerKeepAlive(); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttServerCapabilities> ServerCapabilities(); }
extension(IObservable<IResilientMqttClient> clients) { public IObservable<MqttServerCapabilities> ServerCapabilities(); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttServerCapabilities> ServerCapabilities(); }
extension(IObservableAsync<IResilientMqttClient> clients) { public IObservableAsync<MqttServerCapabilities> ServerCapabilities(); }
extension(IResilientMqttClient client) { public IObservable<MqttServerCapabilities> ServerCapabilities(); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttServerCapabilities> ObserveServerCapabilities(); }
extension(MqttClientConnectResult result) { public MqttServerCapabilities ToServerCapabilities(); }
```
</details>

<a id="api-mqttnet-rx-client-mqttservercapability"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttServerCapability</code></summary>

```text
public enum MqttServerCapability
MaximumQoS = 0
Retain = 1
TopicAlias = 2
MaximumPacketSize = 3
WildcardSubscription = 4
SharedSubscription = 5
SubscriptionIdentifier = 6
```
</details>

<a id="api-mqttnet-rx-client-mqttserverredirect"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttServerRedirect</code></summary>

```text
public sealed record MqttServerRedirect(string? ServerReference, bool IsPermanent)
```
</details>

<a id="api-mqttnet-rx-client-mqttserverredirectextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttServerRedirectExtensions</code></summary>

```text
public static class MqttServerRedirectExtensions
extension(IMqttClient client) { public IObservable<MqttServerRedirect> ServerRedirects(); }
extension(IMqttClient client) { public IObservableAsync<MqttServerRedirect> ObserveServerRedirects(); }
extension(IResilientMqttClient client) { public IObservable<MqttServerRedirect> ServerRedirects(); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttServerRedirect> ObserveServerRedirects(); }
extension(MqttClientConnectResult connectResult) { public bool TryGetServerRedirect([NotNullWhen(true)] out MqttServerRedirect? redirect); }
extension(MqttClientDisconnectedEventArgs args) { public bool TryGetServerRedirect([NotNullWhen(true)] out MqttServerRedirect? redirect); }
extension(MqttClientUnexpectedDisconnectReceivedException exception) { public bool TryGetServerRedirect([NotNullWhen(true)] out MqttServerRedirect? redirect); }
```
</details>

<a id="api-mqttnet-rx-client-mqttsharedsubscription"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttSharedSubscription</code></summary>

```text
public static class MqttSharedSubscription
public static string Create(string group, string topicFilter);
public static bool TryParse(string filter, out string group, out string topicFilter);
```
</details>

<a id="api-mqttnet-rx-client-mqttsubscriptionrejectedexception"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttSubscriptionRejectedException</code></summary>

```text
public sealed class MqttSubscriptionRejectedException : MqttCommunicationException
public MqttSubscriptionRejectedException();
public MqttSubscriptionRejectedException(string message);
public MqttSubscriptionRejectedException(string message, Exception innerException);
public MqttSubscriptionRejectedException(MqttClientSubscribeResult subscribeResult);
public MqttClientSubscribeResult? SubscribeResult { get; }
```
</details>

<a id="api-mqttnet-rx-client-mqttsubscriptionresultextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttSubscriptionResultExtensions</code></summary>

```text
public static class MqttSubscriptionResultExtensions
extension(MqttClientSubscribeResult result) { public bool IsSuccess { get; } }
extension(MqttClientSubscribeResult result) { public IReadOnlyList<MqttClientSubscribeResultItem> FailedItems { get; } }
extension(MqttClientUnsubscribeResult result) { public bool IsSuccess { get; } }
extension(MqttClientUnsubscribeResult result) { public IReadOnlyList<MqttClientUnsubscribeResultItem> FailedItems { get; } }
```
</details>

<a id="api-mqttnet-rx-client-mqttuserpropertyvalue"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttUserPropertyValue</code></summary>

```text
public sealed record MqttUserPropertyValue(string Name, string Value)
```
</details>

<a id="api-mqttnet-rx-client-mqttdpublishextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttdPublishExtensions</code></summary>

```text
public static class MqttdPublishExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, string Payload)> message); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, string Payload)> message, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, string Payload)> message, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, string Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, string Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, string Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, byte[] Payload)> message); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, byte[] Payload)> message, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, byte[] Payload)> message, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, byte[] Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, byte[] Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMessage(IObservable<(string Topic, byte[] Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMessage(IObservable<(string Topic, string Payload)> message); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMessage(IObservable<(string Topic, string Payload)> message, MqttQualityOfServiceLevel qos); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMessage(IObservable<(string Topic, string Payload)> message, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMessage(IObservable<(string Topic, byte[] Payload)> message); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMessage(IObservable<(string Topic, byte[] Payload)> message, MqttQualityOfServiceLevel qos); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMessage(IObservable<(string Topic, byte[] Payload)> message, MqttQualityOfServiceLevel qos, bool retain); }
```
</details>

<a id="api-mqttnet-rx-client-mqttdsubscribeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.MqttdSubscribeExtensions</code></summary>

```text
public static class MqttdSubscribeExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, bool retryOnError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, bool retryOnError); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic, bool retryOnError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic, bool retryOnError); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter, bool retryOnError); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(Action<MqttTopicFilterBuilder> configure); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttQualityOfServiceLevel qos, params string[] topics); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters, bool retryOnError); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttClientSubscribeOptions options); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttClientSubscribeOptions options, bool retryOnError); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToSharedTopic(string group, string topicFilter, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(IReadOnlyList<string> topicFilters, TimeSpan? topicExpiry, TimeProvider timeProvider); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, MqttQualityOfServiceLevel qos); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter, bool retryOnError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(Action<MqttTopicFilterBuilder> configure); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttQualityOfServiceLevel qos, params string[] topics); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters, bool retryOnError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToSharedTopic(string group, string topicFilter, MqttQualityOfServiceLevel qos); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(IReadOnlyList<string> topicFilters, TimeSpan? topicExpiry, TimeProvider timeProvider); }
extension(IObservable<Dictionary<string, object>> dictionary) { public IObservable<object?> Observe(string key); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(params string[] topics); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic); }
extension(IObservable<IMqttClient> client) { public IObservable<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(); }
extension(IObservable<IMqttClient> client) { public IObservable<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(TimeSpan? topicExpiry); }
extension(IObservable<IMqttClient> client) { public IObservable<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(TimeSpan? topicExpiry, TimeProvider timeProvider); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(params string[] topics); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(TimeSpan? topicExpiry); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(TimeSpan? topicExpiry, TimeProvider timeProvider); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> message) { public IObservable<Dictionary<string, object?>?> ToDictionary(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> message) { public IObservable<T?> ToObject<T>(JsonTypeInfo<T> jsonTypeInfo); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> message) { public IObservable<T?> ToObject<T>(Func<string, T?> deserialize); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> message) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereTopicIsMatch(string topic); }
extension(IObservable<object?> observable) { public IObservable<bool> ToBool(); }
extension(IObservable<object?> observable) { public IObservable<byte> ToByte(); }
extension(IObservable<object?> observable) { public IObservable<short> ToInt16(); }
extension(IObservable<object?> observable) { public IObservable<int> ToInt32(); }
extension(IObservable<object?> observable) { public IObservable<long> ToInt64(); }
extension(IObservable<object?> observable) { public IObservable<float> ToSingle(); }
extension(IObservable<object?> observable) { public IObservable<double> ToDouble(); }
extension(IObservable<object?> observable) { public IObservable<string?> ToString(); }
```
</details>

<a id="api-mqttnet-rx-client-observableasyncbridgeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ObservableAsyncBridgeExtensions</code></summary>

```text
public static class ObservableAsyncBridgeExtensions
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, bool retryOnError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, bool retryOnError); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, string Payload)> message); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, string Payload)> message, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, string Payload)> message, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, string Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, string Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, string Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message, Action<MqttApplicationMessageBuilder> messageBuilder, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(params string[] topics); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(TimeSpan? topicExpiry); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(TimeSpan? topicExpiry, TimeProvider timeProvider); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic, bool retryOnError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToNewMessages(string topic, bool retryOnError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMessage(IObservableAsync<(string Topic, string Payload)> message); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMessage(IObservableAsync<(string Topic, string Payload)> message, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMessage(IObservableAsync<(string Topic, string Payload)> message, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMessage(IObservableAsync<(string Topic, byte[] Payload)> message, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(params string[] topics); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(TimeSpan? topicExpiry); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(TimeSpan? topicExpiry, TimeProvider timeProvider); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter, bool retryOnError); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(Action<MqttTopicFilterBuilder> configure); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttQualityOfServiceLevel qos, params string[] topics); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters, bool retryOnError); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttClientSubscribeOptions options); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttClientSubscribeOptions options, bool retryOnError); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToSharedTopic(string group, string topicFilter, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(IReadOnlyList<string> topicFilters, TimeSpan? topicExpiry, TimeProvider timeProvider); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(string topic, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(MqttTopicFilter topicFilter, bool retryOnError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopic(Action<MqttTopicFilterBuilder> configure); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(MqttQualityOfServiceLevel qos, params string[] topics); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToTopics(IReadOnlyList<MqttTopicFilter> topicFilters, bool retryOnError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> SubscribeToSharedTopic(string group, string topicFilter, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<IEnumerable<(string Topic, DateTime LastSeen)>> DiscoverTopics(IReadOnlyList<string> topicFilters, TimeSpan? topicExpiry, TimeProvider timeProvider); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<string> ToUtf8String(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereTopicIsMatch(string topic); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereTopicMatchesAny(params string[] topicFilters); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereTopicIsNotMatch(string topicFilter); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<(MqttApplicationMessageReceivedEventArgs Message, Dictionary<string, string> Values)> ExtractTopicValues(string topicPattern); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereTopicLevelCount(int levelCount); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<string> SelectTopicLevel(int levelIndex); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<RxLinq.IGroupedObservable<string, MqttApplicationMessageReceivedEventArgs>> GroupByTopic(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<RxLinq.IGroupedObservable<string, MqttApplicationMessageReceivedEventArgs>> GroupByTopicLevel(int levelIndex); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<Dictionary<string, object?>?> ToDictionary(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<T?> ToObject<T>(JsonTypeInfo<T> jsonTypeInfo); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<T?> ToObject<T>(Func<string, T?> deserialize); }
extension(IObservableAsync<Dictionary<string, object>> dictionary) { public IObservableAsync<object?> Observe(string key); }
extension(IObservableAsync<object?> observable) { public IObservableAsync<bool> ToBool(); }
extension(IObservableAsync<object?> observable) { public IObservableAsync<byte> ToByte(); }
extension(IObservableAsync<object?> observable) { public IObservableAsync<short> ToInt16(); }
extension(IObservableAsync<object?> observable) { public IObservableAsync<int> ToInt32(); }
extension(IObservableAsync<object?> observable) { public IObservableAsync<long> ToInt64(); }
extension(IObservableAsync<object?> observable) { public IObservableAsync<float> ToSingle(); }
extension(IObservableAsync<object?> observable) { public IObservableAsync<double> ToDouble(); }
extension(IObservableAsync<object?> observable) { public IObservableAsync<string?> ToString(); }
```
</details>

<a id="api-mqttnet-rx-client-observablebridgecompatibilityextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ObservableBridgeCompatibilityExtensions</code></summary>

```text
public static class ObservableBridgeCompatibilityExtensions
extension<T>(IObservable<T> source) { public IObservableAsync<T> ToSignal(); }
extension<T>(IObservableAsync<T> source) { public IObservable<T> ToObservable(); }
```
</details>

<a id="api-mqttnet-rx-client-packetinspectionextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.PacketInspectionExtensions</code></summary>

```text
public static class PacketInspectionExtensions
extension(IObservable<IMqttClient> clients) { public IObservable<IMqttClient> WithPacketInspection(IObserver<InspectMqttPacketEventArgs> observer); }
extension(IObservable<IMqttClient> clients) { public IObservable<IMqttClient> WithPacketInspection(Action<InspectMqttPacketEventArgs> onPacket); }
extension(IObservable<IResilientMqttClient> clients) { public IObservable<IResilientMqttClient> WithPacketInspection(IObserver<InspectMqttPacketEventArgs> observer); }
extension(IObservable<IResilientMqttClient> clients) { public IObservable<IResilientMqttClient> WithPacketInspection(Action<InspectMqttPacketEventArgs> onPacket); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<IMqttClient> WithPacketInspection(IObserver<InspectMqttPacketEventArgs> observer); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<IMqttClient> WithPacketInspection(Action<InspectMqttPacketEventArgs> onPacket); }
extension(IObservableAsync<IResilientMqttClient> clients) { public IObservableAsync<IResilientMqttClient> WithPacketInspection(IObserver<InspectMqttPacketEventArgs> observer); }
extension(IObservableAsync<IResilientMqttClient> clients) { public IObservableAsync<IResilientMqttClient> WithPacketInspection(Action<InspectMqttPacketEventArgs> onPacket); }
```
</details>

<a id="api-mqttnet-rx-client-payloadextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.PayloadExtensions</code></summary>

```text
public static class PayloadExtensions
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<string> ToUtf8String(); }
extension(MqttApplicationMessageReceivedEventArgs e) { public ReadOnlySequence<byte> Payload(); }
extension(MqttApplicationMessageReceivedEventArgs e) { public string PayloadUtf8(); }
```
</details>

<a id="api-mqttnet-rx-client-payloadformat"></a>
<details>
<summary><code>MQTTnet.Rx.Client.PayloadFormat</code></summary>

```text
public enum PayloadFormat
Utf8Text = 0
Json = 1
Boolean = 2
Number = 3
Hex = 4
Base64 = 5
Empty = 6
```
</details>

<a id="api-mqttnet-rx-client-payloadinspector"></a>
<details>
<summary><code>MQTTnet.Rx.Client.PayloadInspector</code></summary>

```text
public static class PayloadInspector
public static PayloadFormat Detect(string text, byte[] payload);
public static string Decode(byte[] payload);
public static bool IsValidJsonPayload(byte[] payload);
public static bool IsStrictUtf8(byte[] payload);
public static bool TryParseFiniteNumber(string text, out double value);
```
</details>

<a id="api-mqttnet-rx-client-reactiveclientoperations"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ReactiveClientOperations</code></summary>

```text
public static class ReactiveClientOperations
public static IObservable<RxUnit> Ping(IObservable<IMqttClient> client);
public static IObservableAsync<RxUnit> Ping(IObservableAsync<IMqttClient> client);
public static IObservable<RxUnit> PingPeriodically(IObservable<IMqttClient> client);
public static IObservable<RxUnit> PingPeriodically(IObservable<IMqttClient> client, TimeSpan? interval);
public static IObservableAsync<RxUnit> PingPeriodically(IObservableAsync<IMqttClient> client);
public static IObservableAsync<RxUnit> PingPeriodically(IObservableAsync<IMqttClient> client, TimeSpan? interval);
public static IObservable<MqttClientSubscribeResult> Subscribe(IObservable<IMqttClient> client, string[] topics);
public static IObservable<MqttClientSubscribeResult> Subscribe(IObservable<IMqttClient> client, string[] topics, MqttQualityOfServiceLevel qualityOfServiceLevel);
public static IObservable<MqttClientSubscribeResult> Subscribe(IObservable<IMqttClient> client, Action<MqttTopicFilterBuilder> topicFilterBuilder);
public static IObservable<MqttClientSubscribeResult> Subscribe(IObservable<IMqttClient> client, params MqttTopicFilter[] topicFilters);
public static IObservableAsync<MqttClientSubscribeResult> Subscribe(IObservableAsync<IMqttClient> client, string[] topics);
public static IObservableAsync<MqttClientSubscribeResult> Subscribe(IObservableAsync<IMqttClient> client, string[] topics, MqttQualityOfServiceLevel qualityOfServiceLevel);
public static IObservableAsync<MqttClientSubscribeResult> Subscribe(IObservableAsync<IMqttClient> client, Action<MqttTopicFilterBuilder> topicFilterBuilder);
public static IObservableAsync<MqttClientSubscribeResult> Subscribe(IObservableAsync<IMqttClient> client, params MqttTopicFilter[] topicFilters);
public static IObservable<MqttClientUnsubscribeResult> Unsubscribe(IObservable<IMqttClient> client, params string[] topics);
public static IObservableAsync<MqttClientUnsubscribeResult> Unsubscribe(IObservableAsync<IMqttClient> client, params string[] topics);
public static IObservable<RxUnit> Disconnect(IObservable<IMqttClient> client);
public static IObservable<RxUnit> Disconnect(IObservable<IMqttClient> client, MqttClientDisconnectOptionsReason reason);
public static IObservableAsync<RxUnit> Disconnect(IObservableAsync<IMqttClient> client);
public static IObservableAsync<RxUnit> Disconnect(IObservableAsync<IMqttClient> client, MqttClientDisconnectOptionsReason reason);
public static IObservable<RxUnit> Reconnect(IObservable<IMqttClient> client);
public static IObservableAsync<RxUnit> Reconnect(IObservableAsync<IMqttClient> client);
public static IObservable<bool> ConnectionStatus(IObservable<IMqttClient> client);
public static IObservableAsync<bool> ConnectionStatus(IObservableAsync<IMqttClient> client);
public static IObservable<IMqttClient> WaitForConnection(IObservable<IMqttClient> client);
public static IObservable<IMqttClient> WaitForConnection(IObservable<IMqttClient> client, TimeSpan? timeout);
public static IObservableAsync<IMqttClient> WaitForConnection(IObservableAsync<IMqttClient> client);
public static IObservableAsync<IMqttClient> WaitForConnection(IObservableAsync<IMqttClient> client, TimeSpan? timeout);
public static IObservable<MqttClientPublishResult> Publish(IObservable<IMqttClient> client, string topic, string payload);
public static IObservable<MqttClientPublishResult> Publish(IObservable<IMqttClient> client, string topic, string payload, MqttQualityOfServiceLevel qos);
public static IObservable<MqttClientPublishResult> Publish(IObservable<IMqttClient> client, string topic, string payload, MqttQualityOfServiceLevel qos, bool retain);
public static IObservable<MqttClientPublishResult> Publish(IObservable<IMqttClient> client, string topic, byte[] payload);
public static IObservable<MqttClientPublishResult> Publish(IObservable<IMqttClient> client, string topic, byte[] payload, MqttQualityOfServiceLevel qos);
public static IObservable<MqttClientPublishResult> Publish(IObservable<IMqttClient> client, string topic, byte[] payload, MqttQualityOfServiceLevel qos, bool retain);
public static IObservable<MqttClientPublishResult> Publish(IObservable<IMqttClient> client, Action<MqttApplicationMessageBuilder> messageBuilder);
public static IObservableAsync<MqttClientPublishResult> Publish(IObservableAsync<IMqttClient> client, string topic, string payload);
public static IObservableAsync<MqttClientPublishResult> Publish(IObservableAsync<IMqttClient> client, string topic, string payload, MqttQualityOfServiceLevel qos);
public static IObservableAsync<MqttClientPublishResult> Publish(IObservableAsync<IMqttClient> client, string topic, string payload, MqttQualityOfServiceLevel qos, bool retain);
public static IObservableAsync<MqttClientPublishResult> Publish(IObservableAsync<IMqttClient> client, string topic, byte[] payload);
public static IObservableAsync<MqttClientPublishResult> Publish(IObservableAsync<IMqttClient> client, string topic, byte[] payload, MqttQualityOfServiceLevel qos);
public static IObservableAsync<MqttClientPublishResult> Publish(IObservableAsync<IMqttClient> client, string topic, byte[] payload, MqttQualityOfServiceLevel qos, bool retain);
public static IObservableAsync<MqttClientPublishResult> Publish(IObservableAsync<IMqttClient> client, Action<MqttApplicationMessageBuilder> messageBuilder);
public static IObservable<MqttClientPublishResult> PublishMany(IObservable<IMqttClient> client, IObservable<MqttApplicationMessage> messages);
public static IObservableAsync<MqttClientPublishResult> PublishMany(IObservableAsync<IMqttClient> client, IObservableAsync<MqttApplicationMessage> messages);
public static IObservable<MqttClientPublishResult> PublishMany(IObservable<IMqttClient> client, IObservable<MqttApplicationMessage> messages, int maxInFlight);
public static IObservableAsync<MqttClientPublishResult> PublishMany(IObservableAsync<IMqttClient> client, IObservableAsync<MqttApplicationMessage> messages, int maxInFlight);
public static IObservable<MqttClientOptions?> GetOptions(IObservable<IMqttClient> client);
public static IObservableAsync<MqttClientOptions?> GetOptions(IObservableAsync<IMqttClient> client);
```
</details>

<a id="api-mqttnet-rx-client-reactiveclientoperationsextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ReactiveClientOperationsExtensions</code></summary>

```text
public static class ReactiveClientOperationsExtensions
extension(IObservable<IMqttClient> client) { public IObservable<RxUnit> Ping(); }
extension(IObservable<IMqttClient> client) { public IObservable<RxUnit> PingPeriodically(); }
extension(IObservable<IMqttClient> client) { public IObservable<RxUnit> PingPeriodically(TimeSpan? interval); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientSubscribeResult> Subscribe(string[] topics); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientSubscribeResult> Subscribe(string[] topics, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientSubscribeResult> Subscribe(Action<MqttTopicFilterBuilder> topicFilterBuilder); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientSubscribeResult> Subscribe(params MqttTopicFilter[] topicFilters); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientUnsubscribeResult> Unsubscribe(params string[] topics); }
extension(IObservable<IMqttClient> client) { public IObservable<RxUnit> Disconnect(); }
extension(IObservable<IMqttClient> client) { public IObservable<RxUnit> Disconnect(MqttClientDisconnectOptionsReason reason); }
extension(IObservable<IMqttClient> client) { public IObservable<RxUnit> Reconnect(); }
extension(IObservable<IMqttClient> client) { public IObservable<bool> ConnectionStatus(); }
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WaitForConnection(); }
extension(IObservable<IMqttClient> client) { public IObservable<IMqttClient> WaitForConnection(TimeSpan? timeout); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> Publish(string topic, string payload); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> Publish(string topic, string payload, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> Publish(string topic, string payload, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> Publish(string topic, byte[] payload); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> Publish(string topic, byte[] payload, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> Publish(string topic, byte[] payload, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> Publish(Action<MqttApplicationMessageBuilder> messageBuilder); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMany(IObservable<MqttApplicationMessage> messages); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMany(IObservable<MqttApplicationMessage> messages, int maxInFlight); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientOptions?> GetOptions(); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<RxUnit> Ping(); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<RxUnit> PingPeriodically(); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<RxUnit> PingPeriodically(TimeSpan? interval); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientSubscribeResult> Subscribe(string[] topics); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientSubscribeResult> Subscribe(string[] topics, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientSubscribeResult> Subscribe(Action<MqttTopicFilterBuilder> topicFilterBuilder); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientSubscribeResult> Subscribe(params MqttTopicFilter[] topicFilters); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientUnsubscribeResult> Unsubscribe(params string[] topics); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<RxUnit> Disconnect(); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<RxUnit> Disconnect(MqttClientDisconnectOptionsReason reason); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<RxUnit> Reconnect(); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<bool> ConnectionStatus(); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<IMqttClient> WaitForConnection(); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<IMqttClient> WaitForConnection(TimeSpan? timeout); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> Publish(string topic, string payload); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> Publish(string topic, string payload, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> Publish(string topic, string payload, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> Publish(string topic, byte[] payload); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> Publish(string topic, byte[] payload, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> Publish(string topic, byte[] payload, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> Publish(Action<MqttApplicationMessageBuilder> messageBuilder); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMany(IObservableAsync<MqttApplicationMessage> messages); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMany(IObservableAsync<MqttApplicationMessage> messages, int maxInFlight); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientOptions?> GetOptions(); }
```
</details>

<a id="api-mqttnet-rx-client-receivedmqttmessage"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ReceivedMqttMessage</code></summary>

```text
public sealed record ReceivedMqttMessage(DateTimeOffset Timestamp, string Source, string Topic, string Payload, PayloadFormat DetectedFormat, MqttQualityOfServiceLevel QualityOfService, bool Retain, long PayloadBytes, byte[] RawPayload, string? ContentType, MqttPayloadFormatIndicator PayloadFormatIndicator, string? ResponseTopic, byte[]? CorrelationData, uint MessageExpiryInterval, IReadOnlyList<uint> SubscriptionIdentifiers, ushort TopicAlias, bool Dup, IReadOnlyList<MqttUserPropertyValue> UserProperties)
public string CorrelationDataHex { get; }
public string RawPayloadBase64 { get; }
public string RawPayloadHex { get; }
public string SubscriptionIdentifiersText { get; }
public string UserPropertiesText { get; }
```
</details>

<a id="api-mqttnet-rx-client-receivedmqttmessageextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ReceivedMqttMessageExtensions</code></summary>

```text
public static class ReceivedMqttMessageExtensions
extension(MqttApplicationMessage message) { public ReceivedMqttMessage ToReceivedMqttMessage(string source, TimeProvider timeProvider); }
extension(MqttApplicationMessage message) { public ReceivedMqttMessage ToReceivedMqttMessage(); }
extension(MqttApplicationMessageReceivedEventArgs args) { public ReceivedMqttMessage ToReceivedMqttMessage(string source, TimeProvider timeProvider); }
extension(MqttApplicationMessageReceivedEventArgs args) { public ReceivedMqttMessage ToReceivedMqttMessage(); }
```
</details>

<a id="api-mqttnet-rx-client-reconnectionresult"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ReconnectionResult</code></summary>

```text
public enum ReconnectionResult
StillConnected = 0
Reconnected = 1
Recovered = 2
NotConnected = 3
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttapplicationmessage"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttApplicationMessage</code></summary>

```text
public class ResilientMqttApplicationMessage
public Guid Id { get; set; }
public MqttApplicationMessage? ApplicationMessage { get; set; }
public DateTimeOffset? EnqueuedAt { get; set; }
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttclientfactory"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttClientFactory</code></summary>

```text
public static class ResilientMqttClientFactory
public static IResilientMqttClient Create(IMqttClient mqttClient, IMqttNetLogger logger);
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttclientoperationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttClientOperationExtensions</code></summary>

```text
public static class ResilientMqttClientOperationExtensions
extension(IResilientMqttClient client) { public IObservable<RxUnit> Enqueue(MqttApplicationMessage message); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Enqueue(ResilientMqttApplicationMessage message); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveEnqueue(MqttApplicationMessage message); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveEnqueue(ResilientMqttApplicationMessage message); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Ping(); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObservePing(); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Start(ResilientMqttClientOptions options); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Start(Action<ResilientMqttClientOptionsBuilder> configure); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveStart(ResilientMqttClientOptions options); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveStart(Action<ResilientMqttClientOptionsBuilder> configure); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Stop(); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Stop(bool cleanDisconnect); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Stop(MqttClientDisconnectOptions options); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Stop(Action<MqttClientDisconnectOptionsBuilder> configure); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveStop(); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveStop(bool cleanDisconnect); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveStop(MqttClientDisconnectOptions options); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveStop(Action<MqttClientDisconnectOptionsBuilder> configure); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Subscribe(IEnumerable<MqttTopicFilter> topicFilters); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Subscribe(MqttClientSubscribeOptions options); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Subscribe(Action<MqttClientSubscribeOptionsBuilder> configure); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveSubscribe(IEnumerable<MqttTopicFilter> topicFilters); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveSubscribe(MqttClientSubscribeOptions options); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveSubscribe(Action<MqttClientSubscribeOptionsBuilder> configure); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Unsubscribe(IEnumerable<string> topics); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Unsubscribe(MqttClientUnsubscribeOptions options); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> Unsubscribe(Action<MqttClientUnsubscribeOptionsBuilder> configure); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveUnsubscribe(IEnumerable<string> topics); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveUnsubscribe(MqttClientUnsubscribeOptions options); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveUnsubscribe(Action<MqttClientUnsubscribeOptionsBuilder> configure); }
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttclientoptions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttClientOptions</code></summary>

```text
public sealed class ResilientMqttClientOptions
public MqttClientOptions? ClientOptions { get; set; }
public TimeSpan AutoReconnectDelay { get; set; }
public MqttReconnectPolicy? ReconnectPolicy { get; set; }
public TimeSpan ConnectionCheckInterval { get; set; }
public IResilientMqttClientStorage? Storage { get; set; }
public int MaxPendingMessages { get; set; } = int.MaxValue;
public MqttPendingMessagesOverflowStrategy PendingMessagesOverflowStrategy { get; set; } = MqttPendingMessagesOverflowStrategy.DropNewMessage;
public int MaxTopicFiltersInSubscribeUnsubscribePackets { get; set; } = int.MaxValue;
public TimeSpan PublishRetryDelay { get; set; }
public int MaxPublishAttempts { get; set; }
public Func<MqttClientPublishResult, bool>? ShouldRetryPublish { get; set; }
public Func<MqttServerRedirect, MqttClientOptions, MqttClientOptions?>? ServerRedirectHandler { get; set; }
public TimeProvider TimeProvider { get; set; } = TimeProvider.System;
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttclientoptionsbuilder"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttClientOptionsBuilder</code></summary>

```text
public class ResilientMqttClientOptionsBuilder
public ResilientMqttClientOptionsBuilder WithMaxPendingMessages(int value);
public ResilientMqttClientOptionsBuilder WithPendingMessagesOverflowStrategy(MqttPendingMessagesOverflowStrategy value);
public ResilientMqttClientOptionsBuilder WithAutoReconnectDelay(in TimeSpan value);
public ResilientMqttClientOptionsBuilder WithStorage(IResilientMqttClientStorage value);
public ResilientMqttClientOptionsBuilder WithClientOptions(MqttClientOptions value);
public ResilientMqttClientOptionsBuilder WithClientOptions(MqttClientOptionsBuilder builder);
public ResilientMqttClientOptionsBuilder WithClientOptions(Action<MqttClientOptionsBuilder> options);
public ResilientMqttClientOptionsBuilder WithMaxTopicFiltersInSubscribeUnsubscribePackets(int value);
public ResilientMqttClientOptionsBuilder WithConnectionCheckInterval(in TimeSpan value);
public ResilientMqttClientOptionsBuilder WithReconnectPolicy(MqttReconnectPolicy value);
public ResilientMqttClientOptionsBuilder WithPublishRetryDelay(in TimeSpan value);
public ResilientMqttClientOptionsBuilder WithMaxPublishAttempts(int value);
public ResilientMqttClientOptionsBuilder WithPublishRetryPolicy(Func<MqttClientPublishResult, bool> value);
public ResilientMqttClientOptionsBuilder WithTimeProvider(TimeProvider value);
public ResilientMqttClientOptionsBuilder WithServerRedirect(Func<MqttServerRedirect, MqttClientOptions, MqttClientOptions?> value);
public ResilientMqttClientOptionsBuilder WithFileStorage(string filePath);
public ResilientMqttClientOptions Build();
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttclientproperties"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttClientProperties</code></summary>

```text
public sealed record ResilientMqttClientProperties(IMqttClient InternalClient, bool IsConnected, bool IsStarted, ResilientMqttClientOptions? Options, int PendingApplicationMessagesCount)
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttclientpropertyextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttClientPropertyExtensions</code></summary>

```text
public static class ResilientMqttClientPropertyExtensions
extension(IResilientMqttClient client) { public ResilientMqttClientProperties Properties(); }
extension(IResilientMqttClient client) { public IObservable<T> Property<T>(Func<IResilientMqttClient, T> selector); }
extension(IResilientMqttClient client) { public IObservableAsync<T> ObserveProperty<T>(Func<IResilientMqttClient, T> selector); }
extension(IResilientMqttClient client) { public IObservable<ResilientMqttClientProperties> PropertySnapshots(); }
extension(IResilientMqttClient client) { public IObservableAsync<ResilientMqttClientProperties> ObservePropertySnapshots(); }
extension(IResilientMqttClient client) { public IObservable<SubscriptionsChangedEventArgs> SubscriptionsChanged(); }
extension(IResilientMqttClient client) { public IObservable<int> PendingApplicationMessagesCountChanges(); }
extension(IResilientMqttClient client) { public IObservableAsync<int> ObservePendingApplicationMessagesCount(); }
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttclienttransportextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttClientTransportExtensions</code></summary>

```text
public static class ResilientMqttClientTransportExtensions
extension(IResilientMqttClient client) { public IObservable<MqttClientConnectingEventArgs> Connecting(); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttClientConnectingEventArgs> ObserveConnecting(); }
extension(IResilientMqttClient client) { public IObservable<InspectMqttPacketEventArgs> InspectPacket(); }
extension(IResilientMqttClient client) { public IObservableAsync<InspectMqttPacketEventArgs> ObserveInspectPacket(); }
extension(IResilientMqttClient client) { public IObservable<MqttClientPublishResult> Publish(MqttApplicationMessage message); }
extension(IResilientMqttClient client) { public IObservable<MqttClientPublishResult> Publish(Action<MqttApplicationMessageBuilder> configure); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublish(MqttApplicationMessage message); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublish(Action<MqttApplicationMessageBuilder> configure); }
extension(IResilientMqttClient client) { public IObservable<RxUnit> SendEnhancedAuthenticationExchangeData(MqttEnhancedAuthenticationExchangeData data); }
extension(IResilientMqttClient client) { public IObservableAsync<RxUnit> ObserveSendEnhancedAuthenticationExchangeData(MqttEnhancedAuthenticationExchangeData data); }
```
</details>

<a id="api-mqttnet-rx-client-resilientmqttrequestresponseextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientMqttRequestResponseExtensions</code></summary>

```text
public static class ResilientMqttRequestResponseExtensions
extension(IObservable<IResilientMqttClient> clients) { public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request); }
extension(IObservable<IResilientMqttClient> clients) { public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options); }
extension(IObservable<IResilientMqttClient> clients) { public IObservable<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler); }
extension(IObservable<IResilientMqttClient> clients) { public IObservable<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservableAsync<IResilientMqttClient> clients) { public IObservableAsync<MqttApplicationMessage> Request(MqttApplicationMessage request); }
extension(IObservableAsync<IResilientMqttClient> clients) { public IObservableAsync<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options); }
extension(IObservableAsync<IResilientMqttClient> clients) { public IObservableAsync<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler); }
extension(IObservableAsync<IResilientMqttClient> clients) { public IObservableAsync<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IResilientMqttClient client) { public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request); }
extension(IResilientMqttClient client) { public IObservable<MqttApplicationMessage> Request(MqttApplicationMessage request, MqttRequestOptions options); }
extension(IResilientMqttClient client) { public IObservable<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler); }
extension(IResilientMqttClient client) { public IObservable<MqttRespondResult> Respond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttApplicationMessage> ObserveRequest(MqttApplicationMessage request); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttApplicationMessage> ObserveRequest(MqttApplicationMessage request, MqttRequestOptions options); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttRespondResult> ObserveRespond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler); }
extension(IResilientMqttClient client) { public IObservableAsync<MqttRespondResult> ObserveRespond(string topicFilter, Func<MqttApplicationMessage, CancellationToken, Task<MqttApplicationMessage>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
```
</details>

<a id="api-mqttnet-rx-client-resilientprocessfailedeventargs"></a>
<details>
<summary><code>MQTTnet.Rx.Client.ResilientProcessFailedEventArgs</code></summary>

```text
public class ResilientProcessFailedEventArgs : EventArgs
public ResilientProcessFailedEventArgs(Exception exception, List<MqttTopicFilter>? addedSubscriptions, List<string>? removedSubscriptions);
public Exception Exception { get; }
public List<string> AddedSubscriptions { get; }
public List<string> RemovedSubscriptions { get; }
```
</details>

<a id="api-mqttnet-rx-client-retainedmessageextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.RetainedMessageExtensions</code></summary>

```text
public static class RetainedMessageExtensions
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> ClearRetainedMessage(string topic); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObserveClearRetainedMessage(string topic); }
extension(IMqttClient client) { public IObservable<IReadOnlyList<MqttApplicationMessage>> GetRetainedMessages(string topicFilter, in TimeSpan quietPeriod); }
extension(IMqttClient client) { public IObservable<IReadOnlyList<MqttApplicationMessage>> GetRetainedMessages(string topicFilter, in TimeSpan quietPeriod, TimeProvider timeProvider); }
extension(IMqttClient client) { public IObservableAsync<IReadOnlyList<MqttApplicationMessage>> ObserveGetRetainedMessages(string topicFilter, in TimeSpan quietPeriod); }
extension(IMqttClient client) { public IObservableAsync<IReadOnlyList<MqttApplicationMessage>> ObserveGetRetainedMessages(string topicFilter, in TimeSpan quietPeriod, TimeProvider timeProvider); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientPublishResult> ClearRetainedMessage(string topic); }
extension(IObservable<IMqttClient> clients) { public IObservable<IReadOnlyList<MqttApplicationMessage>> GetRetainedMessages(string topicFilter, TimeSpan quietPeriod); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientPublishResult> ClearRetainedMessage(string topic); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<IReadOnlyList<MqttApplicationMessage>> GetRetainedMessages(string topicFilter, TimeSpan quietPeriod); }
```
</details>

<a id="api-mqttnet-rx-client-subscriptionidentifierextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.SubscriptionIdentifierExtensions</code></summary>

```text
public static class SubscriptionIdentifierExtensions
extension(IObservable<MqttApplicationMessageReceivedEventArgs> messages) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereSubscriptionIdentifier(uint subscriptionIdentifier); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> messages) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereSubscriptionIdentifier(uint subscriptionIdentifier); }
```
</details>

<a id="api-mqttnet-rx-client-subscriptionschangedeventargs"></a>
<details>
<summary><code>MQTTnet.Rx.Client.SubscriptionsChangedEventArgs</code></summary>

```text
public sealed class SubscriptionsChangedEventArgs(List<MqttClientSubscribeResult> subscribeResult, List<MqttClientUnsubscribeResult> unsubscribeResult) : EventArgs
public List<MqttClientSubscribeResult> SubscribeResult { get; }
public List<MqttClientUnsubscribeResult> UnsubscribeResult { get; }
```
</details>

<a id="api-mqttnet-rx-client-topicaliasextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.TopicAliasExtensions</code></summary>

```text
public static class TopicAliasExtensions
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> PublishWithTopicAliases(IObservable<MqttApplicationMessage> messages, ushort topicAliasMaximum); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublishWithTopicAliases(IObservableAsync<MqttApplicationMessage> messages, ushort topicAliasMaximum); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> ResolveTopicAliases(); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> ResolveTopicAliases(); }
```
</details>

<a id="api-mqttnet-rx-client-topicdiagnostics"></a>
<details>
<summary><code>MQTTnet.Rx.Client.TopicDiagnostics</code></summary>

```text
public static class TopicDiagnostics
public static IReadOnlyList<TopicIssue> Find(ReceivedMqttMessage message);
public static IReadOnlyList<TopicIssue> Find(ReceivedMqttMessage message, TopicDiagnosticsOptions options);
```
</details>

<a id="api-mqttnet-rx-client-topicdiagnosticsoptions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.TopicDiagnosticsOptions</code></summary>

```text
public sealed record TopicDiagnosticsOptions
public static TopicDiagnosticsOptions Default { get; }
public bool IncludeConventions { get; init; }
```
</details>

<a id="api-mqttnet-rx-client-topicfilterextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Client.TopicFilterExtensions</code></summary>

```text
public static class TopicFilterExtensions
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereTopicMatchesAny(params string[] topicFilters); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereTopicIsNotMatch(string topicFilter); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<(MqttApplicationMessageReceivedEventArgs Message, Dictionary<string, string> Values)> ExtractTopicValues(string topicPattern); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereTopicLevelCount(int levelCount); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<string> SelectTopicLevel(int levelIndex); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<RxLinq.IGroupedObservable<string, MqttApplicationMessageReceivedEventArgs>> GroupByTopic(); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<RxLinq.IGroupedObservable<string, MqttApplicationMessageReceivedEventArgs>> GroupByTopicLevel(int levelIndex); }
```
</details>

<a id="api-mqttnet-rx-client-topicissue"></a>
<details>
<summary><code>MQTTnet.Rx.Client.TopicIssue</code></summary>

```text
public sealed record TopicIssue(DateTimeOffset Timestamp, string Topic, TopicIssueKind Kind, string Detail)
```
</details>

<a id="api-mqttnet-rx-client-topicissuekind"></a>
<details>
<summary><code>MQTTnet.Rx.Client.TopicIssueKind</code></summary>

```text
public enum TopicIssueKind
EmptyTopic = 0
ContainsWildcard = 1
ContainsWhitespace = 2
LeadingSlash = 3
ConsecutiveSlash = 4
InvalidPayload = 5
```
</details>

<a id="mqttnetrxserver-api"></a>
### `MQTTnet.Rx.Server`

<a id="api-mqttnet-rx-server-create"></a>
<details>
<summary><code>MQTTnet.Rx.Server.Create</code></summary>

```text
public static class Create
public static MqttServerFactory MqttFactory { get; }
public static void NewMqttFactory(MqttServerFactory mqttFactory);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(Func<MqttServerOptionsBuilder, MqttServerOptions> builder);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IMqttNetLogger logger);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters, IMqttNetLogger logger);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServer(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, MqttServerLifetimeOptions options);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IMqttNetLogger logger);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters, IMqttNetLogger logger);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, MqttServerLifetimeOptions options);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessages(Func<MqttServerOptionsBuilder, MqttServerOptions> builder);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessages(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, string? retainedMessageDirectory);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessages(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IMqttNetLogger logger);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessages(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IMqttNetLogger logger, string? retainedMessageDirectory);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessages(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessages(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters, string? retainedMessageDirectory);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessages(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters, IMqttNetLogger logger);
public static IObservable<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessages(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters, IMqttNetLogger logger, string? retainedMessageDirectory);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessagesSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessagesSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, string? retainedMessageDirectory);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessagesSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IMqttNetLogger logger);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessagesSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IMqttNetLogger logger, string? retainedMessageDirectory);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessagesSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessagesSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters, string? retainedMessageDirectory);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessagesSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters, IMqttNetLogger logger);
public static IObservableAsync<(MqttServer Server, MqttServerSession Disposable)> MqttServerWithRetainedMessagesSignal(Func<MqttServerOptionsBuilder, MqttServerOptions> builder, IEnumerable<IMqttServerAdapter> serverAdapters, IMqttNetLogger logger, string? retainedMessageDirectory);
```
</details>

<a id="api-mqttnet-rx-server-filemqttretainedmessagestore"></a>
<details>
<summary><code>MQTTnet.Rx.Server.FileMqttRetainedMessageStore</code></summary>

```text
public sealed class FileMqttRetainedMessageStore : IMqttRetainedMessageStore
public FileMqttRetainedMessageStore(string path);
public string FilePath { get; }
public ValueTask<IReadOnlyList<MqttApplicationMessage>> LoadAsync(CancellationToken cancellationToken);
public ValueTask SaveAsync(IReadOnlyList<MqttApplicationMessage> messages, CancellationToken cancellationToken);
```
</details>

<a id="api-mqttnet-rx-server-imqttretainedmessagemodel"></a>
<details>
<summary><code>MQTTnet.Rx.Server.IMqttRetainedMessageModel</code></summary>

```text
public interface IMqttRetainedMessageModel
string? ContentType { get; set; }
byte[]? CorrelationData { get; init; }
byte[]? Payload { get; init; }
MqttPayloadFormatIndicator PayloadFormatIndicator { get; set; }
MqttQualityOfServiceLevel QualityOfServiceLevel { get; set; }
string? ResponseTopic { get; set; }
string? Topic { get; set; }
List<MqttUserProperty>? UserProperties { get; init; }
static abstract MqttRetainedMessageModel Create(MqttApplicationMessage message);
MqttApplicationMessage ToApplicationMessage();
```
</details>

<a id="api-mqttnet-rx-server-imqttretainedmessagestore"></a>
<details>
<summary><code>MQTTnet.Rx.Server.IMqttRetainedMessageStore</code></summary>

```text
public interface IMqttRetainedMessageStore
ValueTask<IReadOnlyList<MqttApplicationMessage>> LoadAsync(CancellationToken cancellationToken);
ValueTask SaveAsync(IReadOnlyList<MqttApplicationMessage> messages, CancellationToken cancellationToken);
```
</details>

<a id="api-mqttnet-rx-server-mqttadvertisedcapabilities"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttAdvertisedCapabilities</code></summary>

```text
public sealed record MqttAdvertisedCapabilities
public ushort? ServerKeepAlive { get; init; }
public ushort? ReceiveMaximum { get; init; }
public uint? MaximumPacketSize { get; init; }
public MqttQualityOfServiceLevel? MaximumQualityOfServiceLevel { get; init; }
public ushort? TopicAliasMaximum { get; init; }
public bool? RetainAvailable { get; init; }
public string? ResponseInformation { get; init; }
```
</details>

<a id="api-mqttnet-rx-server-mqttclientstatusextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttClientStatusExtensions</code></summary>

```text
public static class MqttClientStatusExtensions
extension(MqttClientStatus client) { public MqttClientStatusProperties Properties(); }
extension(MqttClientStatus client) { public IObservable<T> Property<T>(Func<MqttClientStatus, T> selector); }
extension(MqttClientStatus client) { public IObservableAsync<T> ObserveProperty<T>(Func<MqttClientStatus, T> selector); }
extension(MqttClientStatus client) { public IObservable<MqttClientStatusProperties> PropertySnapshots(); }
extension(MqttClientStatus client) { public IObservableAsync<MqttClientStatusProperties> ObservePropertySnapshots(); }
extension(MqttClientStatus client) { public IObservable<RxVoid> Disconnect(); }
extension(MqttClientStatus client) { public IObservableAsync<RxVoid> ObserveDisconnect(); }
extension(MqttClientStatus client) { public IObservable<RxVoid> Disconnect(MqttServerClientDisconnectOptions options); }
extension(MqttClientStatus client) { public IObservable<RxVoid> Disconnect(Action<MqttServerClientDisconnectOptionsBuilder> configure); }
extension(MqttClientStatus client) { public IObservableAsync<RxVoid> ObserveDisconnect(MqttServerClientDisconnectOptions options); }
extension(MqttClientStatus client) { public IObservableAsync<RxVoid> ObserveDisconnect(Action<MqttServerClientDisconnectOptionsBuilder> configure); }
extension(MqttClientStatus client) { public IObservable<RxVoid> ResetStatisticsOperation(); }
extension(MqttClientStatus client) { public IObservableAsync<RxVoid> ObserveResetStatistics(); }
extension(MqttClientStatus client) { public MqttClientStatus WithSession(MqttSessionStatus session); }
```
</details>

<a id="api-mqttnet-rx-server-mqttclientstatusproperties"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttClientStatusProperties</code></summary>

```text
public sealed record MqttClientStatusProperties(long BytesReceived, long BytesSent, DateTimeOffset ConnectedTimestamp, EndPoint? RemoteEndPoint, string? Endpoint, string Id, DateTimeOffset LastNonKeepAlivePacketReceivedTimestamp, DateTimeOffset LastPacketReceivedTimestamp, DateTimeOffset LastPacketSentTimestamp, MqttProtocolVersion ProtocolVersion, long ReceivedApplicationMessagesCount, long ReceivedPacketsCount, long SentApplicationMessagesCount, long SentPacketsCount, MqttSessionStatus Session)
```
</details>

<a id="api-mqttnet-rx-server-mqttexpiryevent"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttExpiryEvent</code></summary>

```text
public sealed record MqttExpiryEvent(MqttExpiryKind Kind, string Name)
```
</details>

<a id="api-mqttnet-rx-server-mqttexpirykind"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttExpiryKind</code></summary>

```text
public enum MqttExpiryKind
Session = 0
RetainedMessage = 1
```
</details>

<a id="api-mqttnet-rx-server-mqttrejectionextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttRejectionExtensions</code></summary>

```text
public static class MqttRejectionExtensions
extension(InterceptingPublishEventArgs eventArgs) { public void Reject(MqttPubAckReasonCode reasonCode); }
extension(InterceptingPublishEventArgs eventArgs) { public void Reject(MqttPubAckReasonCode reasonCode, string? reasonString, bool closeConnection); }
extension(InterceptingSubscriptionEventArgs eventArgs) { public void Reject(MqttSubscribeReasonCode reasonCode); }
extension(InterceptingSubscriptionEventArgs eventArgs) { public void Reject(MqttSubscribeReasonCode reasonCode, string? reasonString, bool closeConnection); }
extension(InterceptingUnsubscriptionEventArgs eventArgs) { public void Reject(MqttUnsubscribeReasonCode reasonCode); }
extension(InterceptingUnsubscriptionEventArgs eventArgs) { public void Reject(MqttUnsubscribeReasonCode reasonCode, string? reasonString, bool closeConnection); }
extension(ValidatingConnectionEventArgs eventArgs) { public void Reject(MqttConnectReasonCode reasonCode); }
extension(ValidatingConnectionEventArgs eventArgs) { public void Reject(MqttConnectReasonCode reasonCode, string? reasonString); }
```
</details>

<a id="api-mqttnet-rx-server-mqttretainedmessagemodel"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttRetainedMessageModel</code></summary>

```text
public sealed class MqttRetainedMessageModel : IMqttRetainedMessageModel
public string? ContentType { get; set; }
public byte[]? CorrelationData { get; init; }
public uint MessageExpiryInterval { get; set; }
public byte[]? Payload { get; init; }
public MqttPayloadFormatIndicator PayloadFormatIndicator { get; set; }
public MqttQualityOfServiceLevel QualityOfServiceLevel { get; set; }
public string? ResponseTopic { get; set; }
public string? Topic { get; set; }
public List<MqttUserProperty>? UserProperties { get; init; }
public static MqttRetainedMessageModel Create(MqttApplicationMessage message);
public MqttApplicationMessage ToApplicationMessage();
```
</details>

<a id="api-mqttnet-rx-server-mqttservercapabilityextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerCapabilityExtensions</code></summary>

```text
public static class MqttServerCapabilityExtensions
extension(MqttServer server) { public IDisposable AdvertiseCapabilities(MqttAdvertisedCapabilities capabilities); }
extension(MqttServer server) { public IObservable<InterceptingPacketEventArgs> ConnAckPackets(); }
extension(MqttServer server) { public IObservableAsync<InterceptingPacketEventArgs> ObserveConnAckPackets(); }
```
</details>

<a id="api-mqttnet-rx-server-mqttservercertificateprovider"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerCertificateProvider</code></summary>

```text
public sealed class MqttServerCertificateProvider : ICertificateProvider
public MqttServerCertificateProvider(X509Certificate2 certificate);
public X509Certificate2 GetCertificate();
public void Update(X509Certificate2 certificate);
```
</details>

<a id="api-mqttnet-rx-server-mqttserverconfigurationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerConfigurationExtensions</code></summary>

```text
public static class MqttServerConfigurationExtensions
extension(MqttServer server) { public MqttServer WithAcceptNewConnections(bool value); }
extension(MqttServer server) { public MqttServer WithServerSessionItem(object key, object value); }
extension(MqttServer server) { public MqttServer WithoutServerSessionItem(object key); }
extension(MqttServer server) { public MqttServer ClearServerSessionItems(); }
extension(MqttServer server) { public MqttServer ConfigureServer(Action<MqttServer> configure); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserverendpointextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerEndpointExtensions</code></summary>

```text
public static class MqttServerEndpointExtensions
extension(MqttServerOptionsBuilder builder) { public MqttServerOptionsBuilder WithLoopbackEndpoint(int port); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserverexpiryextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerExpiryExtensions</code></summary>

```text
public static class MqttServerExpiryExtensions
extension(MqttServer server) { public IObservable<MqttExpiryEvent> EnforceExpiry(TimeSpan scanInterval); }
extension(MqttServer server) { public IObservable<MqttExpiryEvent> EnforceExpiry(TimeSpan scanInterval, TimeProvider timeProvider); }
extension(MqttServer server) { public IObservableAsync<MqttExpiryEvent> ObserveEnforceExpiry(TimeSpan scanInterval); }
extension(MqttServer server) { public IObservableAsync<MqttExpiryEvent> ObserveEnforceExpiry(TimeSpan scanInterval, TimeProvider timeProvider); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserverextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerExtensions</code></summary>

```text
public static class MqttServerExtensions
extension(MqttServer server) { public IObservable<ApplicationMessageEnqueuedEventArgs> ApplicationMessageEnqueuedOrDropped(); }
extension(MqttServer server) { public IObservableAsync<ApplicationMessageEnqueuedEventArgs> ObserveApplicationMessageEnqueuedOrDropped(); }
extension(MqttServer server) { public IObservable<ApplicationMessageNotConsumedEventArgs> ApplicationMessageNotConsumed(); }
extension(MqttServer server) { public IObservableAsync<ApplicationMessageNotConsumedEventArgs> ObserveApplicationMessageNotConsumed(); }
extension(MqttServer server) { public IObservable<ClientAcknowledgedPublishPacketEventArgs> ClientAcknowledgedPublishPacket(); }
extension(MqttServer server) { public IObservableAsync<ClientAcknowledgedPublishPacketEventArgs> ObserveClientAcknowledgedPublishPacket(); }
extension(MqttServer server) { public IObservable<ClientConnectedEventArgs> ClientConnected(); }
extension(MqttServer server) { public IObservableAsync<ClientConnectedEventArgs> ObserveClientConnected(); }
extension(MqttServer server) { public IObservable<ClientDisconnectedEventArgs> ClientDisconnected(); }
extension(MqttServer server) { public IObservableAsync<ClientDisconnectedEventArgs> ObserveClientDisconnected(); }
extension(MqttServer server) { public IObservable<ClientSubscribedTopicEventArgs> ClientSubscribedTopic(); }
extension(MqttServer server) { public IObservableAsync<ClientSubscribedTopicEventArgs> ObserveClientSubscribedTopic(); }
extension(MqttServer server) { public IObservable<ClientUnsubscribedTopicEventArgs> ClientUnsubscribedTopic(); }
extension(MqttServer server) { public IObservableAsync<ClientUnsubscribedTopicEventArgs> ObserveClientUnsubscribedTopic(); }
extension(MqttServer server) { public IObservable<InterceptingClientApplicationMessageEnqueueEventArgs> InterceptingClientEnqueue(); }
extension(MqttServer server) { public IObservableAsync<InterceptingClientApplicationMessageEnqueueEventArgs> ObserveInterceptingClientEnqueue(); }
extension(MqttServer server) { public IObservable<InterceptingPacketEventArgs> InterceptingInboundPacket(); }
extension(MqttServer server) { public IObservableAsync<InterceptingPacketEventArgs> ObserveInterceptingInboundPacket(); }
extension(MqttServer server) { public IObservable<InterceptingPacketEventArgs> InterceptingOutboundPacket(); }
extension(MqttServer server) { public IObservableAsync<InterceptingPacketEventArgs> ObserveInterceptingOutboundPacket(); }
extension(MqttServer server) { public IObservable<InterceptingPublishEventArgs> InterceptingPublish(); }
extension(MqttServer server) { public IObservableAsync<InterceptingPublishEventArgs> ObserveInterceptingPublish(); }
extension(MqttServer server) { public IObservable<InterceptingSubscriptionEventArgs> InterceptingSubscription(); }
extension(MqttServer server) { public IObservableAsync<InterceptingSubscriptionEventArgs> ObserveInterceptingSubscription(); }
extension(MqttServer server) { public IObservable<InterceptingUnsubscriptionEventArgs> InterceptingUnsubscription(); }
extension(MqttServer server) { public IObservableAsync<InterceptingUnsubscriptionEventArgs> ObserveInterceptingUnsubscription(); }
extension(MqttServer server) { public IObservable<LoadingRetainedMessagesEventArgs> LoadingRetainedMessage(); }
extension(MqttServer server) { public IObservableAsync<LoadingRetainedMessagesEventArgs> ObserveLoadingRetainedMessage(); }
extension(MqttServer server) { public IObservable<EventArgs> PreparingSession(); }
extension(MqttServer server) { public IObservableAsync<EventArgs> ObservePreparingSession(); }
extension(MqttServer server) { public IObservable<QueueMessageOverwrittenEventArgs> QueuedApplicationMessageOverwritten(); }
extension(MqttServer server) { public IObservableAsync<QueueMessageOverwrittenEventArgs> ObserveQueuedApplicationMessageOverwritten(); }
extension(MqttServer server) { public IObservable<RetainedMessageChangedEventArgs> RetainedMessageChanged(); }
extension(MqttServer server) { public IObservableAsync<RetainedMessageChangedEventArgs> ObserveRetainedMessageChanged(); }
extension(MqttServer server) { public IObservable<EventArgs> RetainedMessagesCleared(); }
extension(MqttServer server) { public IObservableAsync<EventArgs> ObserveRetainedMessagesCleared(); }
extension(MqttServer server) { public IObservable<SessionDeletedEventArgs> SessionDeleted(); }
extension(MqttServer server) { public IObservableAsync<SessionDeletedEventArgs> ObserveSessionDeleted(); }
extension(MqttServer server) { public IObservable<EventArgs> Started(); }
extension(MqttServer server) { public IObservableAsync<EventArgs> ObserveStarted(); }
extension(MqttServer server) { public IObservable<EventArgs> Stopped(); }
extension(MqttServer server) { public IObservableAsync<EventArgs> ObserveStopped(); }
extension(MqttServer server) { public IObservable<ValidatingConnectionEventArgs> ValidatingConnection(); }
extension(MqttServer server) { public IObservableAsync<ValidatingConnectionEventArgs> ObserveValidatingConnection(); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserverinjectionextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerInjectionExtensions</code></summary>

```text
public static class MqttServerInjectionExtensions
extension(MqttServer server) { public IObservable<RxVoid> InjectApplicationMessageOperation(string topic, string? payload); }
extension(MqttServer server) { public IObservable<RxVoid> InjectApplicationMessageOperation(string topic, string? payload, MqttQualityOfServiceLevel qualityOfServiceLevel, bool retain); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveInjectApplicationMessage(string topic, string? payload); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveInjectApplicationMessage(string topic, string? payload, MqttQualityOfServiceLevel qualityOfServiceLevel, bool retain); }
extension(MqttServer server) { public IObservable<RxVoid> InjectApplicationMessages(IObservable<MqttApplicationMessage> messages); }
extension(MqttServer server) { public IObservable<RxVoid> InjectApplicationMessages(IObservable<InjectedMqttApplicationMessage> messages); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveInjectApplicationMessages(IObservableAsync<MqttApplicationMessage> messages); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveInjectApplicationMessages(IObservableAsync<InjectedMqttApplicationMessage> messages); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserverlifetimeoptions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerLifetimeOptions</code></summary>

```text
public sealed record MqttServerLifetimeOptions
public Func<MqttServer, IDisposable>? ConfigureBeforeStart { get; init; }
public MqttServerStopOptions? StopOptions { get; init; }
public IMqttRetainedMessageStore? RetainedMessageStore { get; init; }
public IMqttNetLogger? Logger { get; init; }
public IEnumerable<IMqttServerAdapter>? Adapters { get; init; }
```
</details>

<a id="api-mqttnet-rx-server-mqttservermonitoringextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerMonitoringExtensions</code></summary>

```text
public static class MqttServerMonitoringExtensions
extension(MqttServer server) { public IObservable<IReadOnlyList<MqttClientStatusProperties>> ClientsChanges(); }
extension(MqttServer server) { public IObservableAsync<IReadOnlyList<MqttClientStatusProperties>> ObserveClientsChanges(); }
extension(MqttServer server) { public IObservable<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>> SubscriptionsChanges(); }
extension(MqttServer server) { public IObservableAsync<IReadOnlyDictionary<string, IReadOnlyList<MqttTopicFilter>>> ObserveSubscriptionsChanges(); }
extension(MqttServer server) { public IObservable<MqttServerStatistics> Statistics(TimeSpan interval); }
extension(MqttServer server) { public IObservable<MqttServerStatistics> Statistics(TimeSpan interval, TimeProvider timeProvider); }
extension(MqttServer server) { public IObservableAsync<MqttServerStatistics> ObserveStatistics(TimeSpan interval); }
extension(MqttServer server) { public IObservableAsync<MqttServerStatistics> ObserveStatistics(TimeSpan interval, TimeProvider timeProvider); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserveroperationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerOperationExtensions</code></summary>

```text
public static class MqttServerOperationExtensions
extension(MqttServer server) { public IObservable<RxVoid> DeleteRetainedMessages(); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveDeleteRetainedMessages(); }
extension(MqttServer server) { public IObservable<RxVoid> DisconnectClient(string clientId); }
extension(MqttServer server) { public IObservable<RxVoid> DisconnectClient(string clientId, MqttDisconnectReasonCode reasonCode); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveDisconnectClient(string clientId); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveDisconnectClient(string clientId, MqttDisconnectReasonCode reasonCode); }
extension(MqttServer server) { public IObservable<RxVoid> DisconnectClient(string clientId, MqttServerClientDisconnectOptions options); }
extension(MqttServer server) { public IObservable<RxVoid> DisconnectClient(string clientId, Action<MqttServerClientDisconnectOptionsBuilder> configure); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveDisconnectClient(string clientId, MqttServerClientDisconnectOptions options); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveDisconnectClient(string clientId, Action<MqttServerClientDisconnectOptionsBuilder> configure); }
extension(MqttServer server) { public IObservable<IList<MqttClientStatus>> GetClients(); }
extension(MqttServer server) { public IObservableAsync<IList<MqttClientStatus>> ObserveClients(); }
extension(MqttServer server) { public IObservable<MqttApplicationMessage> GetRetainedMessage(string topic); }
extension(MqttServer server) { public IObservableAsync<MqttApplicationMessage> ObserveRetainedMessage(string topic); }
extension(MqttServer server) { public IObservable<IList<MqttApplicationMessage>> GetRetainedMessages(); }
extension(MqttServer server) { public IObservableAsync<IList<MqttApplicationMessage>> ObserveRetainedMessages(); }
extension(MqttServer server) { public IObservable<MqttSessionStatus> GetSession(string clientId); }
extension(MqttServer server) { public IObservableAsync<MqttSessionStatus> ObserveSession(string clientId); }
extension(MqttServer server) { public IObservable<IList<MqttSessionStatus>> GetSessions(); }
extension(MqttServer server) { public IObservableAsync<IList<MqttSessionStatus>> ObserveSessions(); }
extension(MqttServer server) { public IObservable<RxVoid> InjectApplicationMessageOperation(InjectedMqttApplicationMessage message); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveInjectApplicationMessage(InjectedMqttApplicationMessage message); }
extension(MqttServer server) { public IObservable<RxVoid> Start(); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveStart(); }
extension(MqttServer server) { public IObservable<RxVoid> Stop(); }
extension(MqttServer server) { public IObservable<RxVoid> Stop(MqttServerStopOptions options); }
extension(MqttServer server) { public IObservable<RxVoid> Stop(Action<MqttServerStopOptionsBuilder> configure); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveStop(); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveStop(MqttServerStopOptions options); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveStop(Action<MqttServerStopOptionsBuilder> configure); }
extension(MqttServer server) { public IObservable<RxVoid> SubscribeClient(string clientId, string topic); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveSubscribeClient(string clientId, string topic); }
extension(MqttServer server) { public IObservable<RxVoid> SubscribeClient(string clientId, ICollection<MqttTopicFilter> topicFilters); }
extension(MqttServer server) { public IObservable<RxVoid> SubscribeClient(string clientId, Action<MqttTopicFilterBuilder> configure); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveSubscribeClient(string clientId, ICollection<MqttTopicFilter> topicFilters); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveSubscribeClient(string clientId, Action<MqttTopicFilterBuilder> configure); }
extension(MqttServer server) { public IObservable<RxVoid> UnsubscribeClient(string clientId, ICollection<string> topicFilters); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveUnsubscribeClient(string clientId, ICollection<string> topicFilters); }
extension(MqttServer server) { public IObservable<RxVoid> UpdateRetainedMessage(MqttApplicationMessage message); }
extension(MqttServer server) { public IObservableAsync<RxVoid> ObserveUpdateRetainedMessage(MqttApplicationMessage message); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserveroptionsconfigurationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerOptionsConfigurationExtensions</code></summary>

```text
public static class MqttServerOptionsConfigurationExtensions
extension(MqttServerClientDisconnectOptionsBuilder builder) { public MqttServerClientDisconnectOptionsBuilder ConfigureOptions(Action<MqttServerClientDisconnectOptions> configure); }
extension(MqttServerOptionsBuilder builder) { public MqttServerOptionsBuilder ConfigureOptions(Action<MqttServerOptions> configure); }
extension(MqttServerStopOptionsBuilder builder) { public MqttServerStopOptionsBuilder ConfigureOptions(Action<MqttServerStopOptions> configure); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserverproperties"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerProperties</code></summary>

```text
public sealed record MqttServerProperties(bool AcceptNewConnections, bool IsStarted, IReadOnlyDictionary<object, object?> ServerSessionItems)
```
</details>

<a id="api-mqttnet-rx-server-mqttserverpropertyextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerPropertyExtensions</code></summary>

```text
public static class MqttServerPropertyExtensions
extension(MqttServer server) { public MqttServerProperties Properties(); }
extension(MqttServer server) { public IObservable<T> Property<T>(Func<MqttServer, T> selector); }
extension(MqttServer server) { public IObservableAsync<T> ObserveProperty<T>(Func<MqttServer, T> selector); }
extension(MqttServer server) { public IObservable<MqttServerProperties> PropertySnapshots(); }
extension(MqttServer server) { public IObservableAsync<MqttServerProperties> ObservePropertySnapshots(); }
extension(MqttServer server) { public IObservable<bool> AcceptNewConnectionsValue(); }
extension(MqttServer server) { public IObservableAsync<bool> ObserveAcceptNewConnections(); }
extension(MqttServer server) { public IObservable<IReadOnlyDictionary<object, object?>> ServerSessionItemsSnapshot(); }
extension(MqttServer server) { public IObservableAsync<IReadOnlyDictionary<object, object?>> ObserveServerSessionItemsSnapshot(); }
extension(MqttServer server) { public IObservable<bool> IsStartedChanges(); }
extension(MqttServer server) { public IObservableAsync<bool> ObserveIsStartedChanges(); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserversequenceconfigurationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerSequenceConfigurationExtensions</code></summary>

```text
public static class MqttServerSequenceConfigurationExtensions
extension(IObservable<MqttServer> servers) { public IObservable<MqttServer> ConfigureServer(Action<MqttServer> configure); }
extension(IObservableAsync<MqttServer> servers) { public IObservableAsync<MqttServer> ConfigureServer(Action<MqttServer> configure); }
```
</details>

<a id="api-mqttnet-rx-server-mqttserversession"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerSession</code></summary>

```text
public sealed class MqttServerSession : IDisposable, IAsyncDisposable
public bool IsDisposed { get; }
public MqttServer Server { get; }
public void Add(IDisposable resource);
public void Dispose();
public ValueTask DisposeAsync();
```
</details>

<a id="api-mqttnet-rx-server-mqttserverstatistics"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerStatistics</code></summary>

```text
public sealed record MqttServerStatistics(bool IsStarted, int ClientCount, int SessionCount, int RetainedMessageCount, long BytesReceived, long BytesSent, long ReceivedPacketsCount, long SentPacketsCount, long ReceivedApplicationMessagesCount, long SentApplicationMessagesCount, long PendingApplicationMessagesCount)
```
</details>

<a id="api-mqttnet-rx-server-mqttservertransportoptionsextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttServerTransportOptionsExtensions</code></summary>

```text
public static class MqttServerTransportOptionsExtensions
extension(MqttServerOptionsBuilder builder) { public MqttServerOptionsBuilder WithKeepAliveMonitorInterval(TimeSpan interval); }
extension(MqttServerOptionsBuilder builder) { public MqttServerOptionsBuilder WithWriterBuffer(int initialSize, int maximumSize); }
extension(MqttServerOptionsBuilder builder) { public MqttServerOptionsBuilder WithNoDelay(bool isEnabled); }
extension(MqttServerOptionsBuilder builder) { public MqttServerOptionsBuilder WithLinger(LingerOption linger); }
extension(MqttServerOptionsBuilder builder) { [UnsupportedOSPlatform] [UnsupportedOSPlatform] public MqttServerOptionsBuilder WithCipherSuites(params TlsCipherSuite[] cipherSuites); }
```
</details>

<a id="api-mqttnet-rx-server-mqttsessionenqueueresult"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttSessionEnqueueResult</code></summary>

```text
public sealed record MqttSessionEnqueueResult(bool IsEnqueued, InjectMqttApplicationMessageResult? InjectResult)
```
</details>

<a id="api-mqttnet-rx-server-mqttsessionstatusextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttSessionStatusExtensions</code></summary>

```text
public static class MqttSessionStatusExtensions
extension(MqttSessionStatus session) { public MqttSessionStatusProperties Properties(); }
extension(MqttSessionStatus session) { public IObservable<T> Property<T>(Func<MqttSessionStatus, T> selector); }
extension(MqttSessionStatus session) { public IObservableAsync<T> ObserveProperty<T>(Func<MqttSessionStatus, T> selector); }
extension(MqttSessionStatus session) { public IObservable<MqttSessionStatusProperties> PropertySnapshots(); }
extension(MqttSessionStatus session) { public IObservableAsync<MqttSessionStatusProperties> ObservePropertySnapshots(); }
extension(MqttSessionStatus session) { public MqttSessionStatus WithSessionItem(object key, object value); }
extension(MqttSessionStatus session) { public MqttSessionStatus WithoutSessionItem(object key); }
extension(MqttSessionStatus session) { public MqttSessionStatus ClearSessionItems(); }
extension(MqttSessionStatus session) { public IObservable<RxVoid> ClearApplicationMessagesQueue(); }
extension(MqttSessionStatus session) { public IObservableAsync<RxVoid> ObserveClearApplicationMessagesQueue(); }
extension(MqttSessionStatus session) { public IObservable<RxVoid> Delete(); }
extension(MqttSessionStatus session) { public IObservableAsync<RxVoid> ObserveDelete(); }
extension(MqttSessionStatus session) { public IObservable<InjectMqttApplicationMessageResult> DeliverApplicationMessage(MqttApplicationMessage message); }
extension(MqttSessionStatus session) { public IObservableAsync<InjectMqttApplicationMessageResult> ObserveDeliverApplicationMessage(MqttApplicationMessage message); }
extension(MqttSessionStatus session) { public IObservable<MqttSessionEnqueueResult> TryEnqueueApplicationMessage(MqttApplicationMessage message); }
extension(MqttSessionStatus session) { public IObservableAsync<MqttSessionEnqueueResult> ObserveTryEnqueueApplicationMessage(MqttApplicationMessage message); }
```
</details>

<a id="api-mqttnet-rx-server-mqttsessionstatusproperties"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttSessionStatusProperties</code></summary>

```text
public sealed record MqttSessionStatusProperties(DateTimeOffset CreatedTimestamp, DateTimeOffset? DisconnectedTimestamp, uint ExpiryInterval, string Id, IReadOnlyDictionary<object, object?> Items, long PendingApplicationMessagesCount)
```
</details>

<a id="api-mqttnet-rx-server-mqttuserpropertiesjsonconverter"></a>
<details>
<summary><code>MQTTnet.Rx.Server.MqttUserPropertiesJsonConverter</code></summary>

```text
public sealed class MqttUserPropertiesJsonConverter : JsonConverter<List<MqttUserProperty>>
public override List<MqttUserProperty> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options);
public override void Write(Utf8JsonWriter writer, List<MqttUserProperty> value, JsonSerializerOptions options);
```
</details>

<a id="api-mqttnet-rx-server-validatingconnectionoperationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Server.ValidatingConnectionOperationExtensions</code></summary>

```text
public static class ValidatingConnectionOperationExtensions
extension(ValidatingConnectionEventArgs eventArgs) { public IObservable<ExchangeEnhancedAuthenticationResult> ExchangeEnhancedAuthentication(ExchangeEnhancedAuthenticationOptions options); }
extension(ValidatingConnectionEventArgs eventArgs) { public IObservableAsync<ExchangeEnhancedAuthenticationResult> ObserveExchangeEnhancedAuthentication(ExchangeEnhancedAuthenticationOptions options); }
extension(ValidatingConnectionEventArgs eventArgs) { public IObservable<ExchangeEnhancedAuthenticationResult> ExchangeEnhancedAuthentication(Action<ExchangeEnhancedAuthenticationOptionsFactory> configure); }
extension(ValidatingConnectionEventArgs eventArgs) { public IObservableAsync<ExchangeEnhancedAuthenticationResult> ObserveExchangeEnhancedAuthentication(Action<ExchangeEnhancedAuthenticationOptionsFactory> configure); }
```
</details>

<a id="mqttnetrxaspnetcore-api"></a>
### `MQTTnet.Rx.AspNetCore`

<a id="api-mqttnet-rx-aspnetcore-mqttaspnetcorehostingextensions"></a>
<details>
<summary><code>MQTTnet.Rx.AspNetCore.MqttAspNetCoreHostingExtensions</code></summary>

```text
public static class MqttAspNetCoreHostingExtensions
extension(IApplicationBuilder app) { public IApplicationBuilder ConfigureMqttServer(Action<MqttServer> configure); }
extension(IApplicationBuilder app) { public IApplicationBuilder AttachToMqttServer(Func<MqttServer, IDisposable> attach); }
extension(IConnectionBuilder builder) { public IConnectionBuilder UseMqttConnectionHandler(); }
extension(IEndpointRouteBuilder endpoints) { public IEndpointRouteBuilder MapMqttEndpoint(string pattern); }
extension(IEndpointRouteBuilder endpoints) { public ConnectionEndpointRouteBuilder MapMqttEndpoint(string pattern, Action<HttpConnectionDispatcherOptions> configure); }
extension(IEndpointRouteBuilder endpoints) { public IEndpointConventionBuilder MapMqttWebSocket(string pattern); }
```
</details>

<a id="api-mqttnet-rx-aspnetcore-mqttaspnetcoreservicecollectionextensions"></a>
<details>
<summary><code>MQTTnet.Rx.AspNetCore.MqttAspNetCoreServiceCollectionExtensions</code></summary>

```text
public static class MqttAspNetCoreServiceCollectionExtensions
extension(IServiceCollection services) { public IServiceCollection WithHostedMqttServer(); }
extension(IServiceCollection services) { public IServiceCollection WithHostedMqttServer(MqttServerOptions options); }
extension(IServiceCollection services) { public IServiceCollection WithHostedMqttServer(Action<MqttServerOptionsBuilder>? configure); }
extension(IServiceCollection services) { public IServiceCollection WithHostedMqttServerServices(Action<AspNetMqttServerOptionsBuilder> configure); }
extension(IServiceCollection services) { public IServiceCollection WithMqttConnectionHandler(); }
extension(IServiceCollection services) { public IServiceCollection WithMqttConnections(); }
extension(IServiceCollection services) { public IServiceCollection WithMqttLogger(IMqttNetLogger logger); }
extension(IServiceCollection services) { public IServiceCollection WithMqttServer(); }
extension(IServiceCollection services) { public IServiceCollection WithMqttServer(Action<MqttServerOptionsBuilder>? configure); }
extension(IServiceCollection services) { public IServiceCollection WithMqttTcpServerAdapter(); }
extension(IServiceCollection services) { public IServiceCollection WithMqttWebSocketServerAdapter(); }
```
</details>

<a id="api-mqttnet-rx-aspnetcore-mqttconnectioncontextextensions"></a>
<details>
<summary><code>MQTTnet.Rx.AspNetCore.MqttConnectionContextExtensions</code></summary>

```text
public static class MqttConnectionContextExtensions
extension(MqttConnectionContext connection) { public MqttConnectionProperties Properties(); }
extension(MqttConnectionContext connection) { public MqttConnectionContext ResetConnectionStatistics(); }
extension(MqttConnectionContext connection) { public IObservable<RxVoid> Connect(); }
extension(MqttConnectionContext connection) { public IObservableAsync<RxVoid> ConnectSignal(); }
extension(MqttConnectionContext connection) { public IObservable<RxVoid> Disconnect(); }
extension(MqttConnectionContext connection) { public IObservableAsync<RxVoid> DisconnectSignal(); }
extension(MqttConnectionContext connection) { public IObservable<MqttPacket> ReceivePacket(); }
extension(MqttConnectionContext connection) { public IObservableAsync<MqttPacket> ReceivePacketSignal(); }
extension(MqttConnectionContext connection) { public IObservable<MqttPacket> ReceivePackets(); }
extension(MqttConnectionContext connection) { public IObservableAsync<MqttPacket> ObserveReceivePackets(); }
extension(MqttConnectionContext connection) { public IObservable<RxVoid> SendPacket(MqttPacket packet); }
extension(MqttConnectionContext connection) { public IObservableAsync<RxVoid> SendPacketSignal(MqttPacket packet); }
```
</details>

<a id="api-mqttnet-rx-aspnetcore-mqttconnectionproperties"></a>
<details>
<summary><code>MQTTnet.Rx.AspNetCore.MqttConnectionProperties</code></summary>

```text
public sealed record MqttConnectionProperties(long BytesReceived, long BytesSent, X509Certificate2? ClientCertificate, bool IsSecureConnection, EndPoint? LocalEndPoint, EndPoint? RemoteEndPoint, MqttPacketFormatterAdapter PacketFormatterAdapter)
```
</details>

<a id="api-mqttnet-rx-aspnetcore-mqtthostedserverextensions"></a>
<details>
<summary><code>MQTTnet.Rx.AspNetCore.MqttHostedServerExtensions</code></summary>

```text
public static class MqttHostedServerExtensions
extension(MqttHostedServer server) { public MqttHostedServer WithAcceptNewConnections(bool acceptNewConnections); }
extension(MqttHostedServer server) { public MqttHostedServer WithServerSessionItem(object key, object value); }
extension(MqttHostedServer server) { public MqttHostedServer ConfigureHostedServer(Action<MqttHostedServer> configure); }
extension(MqttHostedServer server) { public IObservable<bool> IsStartedChanges(); }
extension(MqttHostedServer server) { public IObservableAsync<bool> ObserveIsStarted(); }
```
</details>

<a id="api-mqttnet-rx-aspnetcore-mqttkestrelextensions"></a>
<details>
<summary><code>MQTTnet.Rx.AspNetCore.MqttKestrelExtensions</code></summary>

```text
public static class MqttKestrelExtensions
extension(KestrelServerOptions options) { public KestrelServerOptions ListenMqtt(int port); }
extension(KestrelServerOptions options) { public KestrelServerOptions ListenMqtt(IPEndPoint endPoint); }
extension(KestrelServerOptions options) { public KestrelServerOptions ListenMqttTls(int port, Action<HttpsConnectionAdapterOptions> configure); }
extension(KestrelServerOptions options) { public KestrelServerOptions ListenMqttTls(IPEndPoint endPoint, Action<HttpsConnectionAdapterOptions> configure); }
```
</details>

<a id="api-mqttnet-rx-aspnetcore-mqttwebsocketserveradapterextensions"></a>
<details>
<summary><code>MQTTnet.Rx.AspNetCore.MqttWebSocketServerAdapterExtensions</code></summary>

```text
public static class MqttWebSocketServerAdapterExtensions
extension(MqttWebSocketServerAdapter adapter) { public IObservable<RxVoid> RunConnection(WebSocket webSocket, HttpContext httpContext); }
extension(MqttWebSocketServerAdapter adapter) { public IObservableAsync<RxVoid> ObserveRunConnection(WebSocket webSocket, HttpContext httpContext); }
```
</details>

<a id="mqttnetrxextensionsrpc-api"></a>
### `MQTTnet.Rx.Extensions.Rpc`

<a id="api-mqttnet-rx-extensions-rpc-mqttrpchandledrequest"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.Rpc.MqttRpcHandledRequest</code></summary>

```text
public sealed record MqttRpcHandledRequest(MqttRpcRequest Request, Exception? Failure)
```
</details>

<a id="api-mqttnet-rx-extensions-rpc-mqttrpcreactiveextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.Rpc.MqttRpcReactiveExtensions</code></summary>

```text
public static class MqttRpcReactiveExtensions
extension(IMqttClient mqttClient) { public IMqttRpcClient CreateRpcClient(); }
extension(IMqttClient mqttClient) { public IMqttRpcClient CreateRpcClient(Action<MqttRpcClientOptionsBuilder> configure); }
extension(IMqttRpcClient client) { public IObservable<byte[]> Execute(TimeSpan timeout, string methodName, byte[] payload); }
extension(IMqttRpcClient client) { public IObservable<byte[]> Execute(TimeSpan timeout, string methodName, byte[] payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservable<byte[]> Execute(TimeSpan timeout, string methodName, byte[] payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
extension(IMqttRpcClient client) { public IObservable<byte[]> Execute(TimeSpan timeout, string methodName, string payload); }
extension(IMqttRpcClient client) { public IObservable<byte[]> Execute(TimeSpan timeout, string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservable<byte[]> Execute(TimeSpan timeout, string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(string methodName, byte[] payload); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(string methodName, byte[] payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(string methodName, byte[] payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(string methodName, string payload); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
extension(IMqttRpcClient client) { public IObservable<string> ExecuteString(TimeSpan timeout, string methodName, string payload); }
extension(IMqttRpcClient client) { public IObservable<string> ExecuteString(TimeSpan timeout, string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservable<string> ExecuteString(TimeSpan timeout, string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
extension(IMqttRpcClient client) { public IObservableAsync<string> ObserveExecuteString(string methodName, string payload); }
extension(IMqttRpcClient client) { public IObservableAsync<string> ObserveExecuteString(string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservableAsync<string> ObserveExecuteString(string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
extension(MqttRpcClientOptionsBuilder builder) { public MqttRpcClientOptionsBuilder UseTopicGenerationStrategy(IMqttRpcClientTopicGenerationStrategy strategy); }
public static IDictionary<string, object> EmptyParameters();
```
</details>

<a id="api-mqttnet-rx-extensions-rpc-mqttrpcrequest"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.Rpc.MqttRpcRequest</code></summary>

```text
public sealed record MqttRpcRequest(string MethodName, byte[] Payload, string ResponseTopic, byte[]? CorrelationData)
```
</details>

<a id="api-mqttnet-rx-extensions-rpc-mqttrpcresponderextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.Rpc.MqttRpcResponderExtensions</code></summary>

```text
public static class MqttRpcResponderExtensions
extension(IMqttClient client) { public IObservable<MqttRpcHandledRequest> HandleRpc(string methodName, Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler); }
extension(IMqttClient client) { public IObservable<MqttRpcHandledRequest> HandleRpc(string methodName, Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttClient client) { public IObservableAsync<MqttRpcHandledRequest> ObserveHandleRpc(string methodName, Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler); }
extension(IMqttClient client) { public IObservableAsync<MqttRpcHandledRequest> ObserveHandleRpc(string methodName, Func<MqttRpcRequest, CancellationToken, ValueTask<byte[]>> handler, MqttQualityOfServiceLevel qualityOfServiceLevel); }
```
</details>

<a id="api-mqttnet-rx-extensions-rpc-mqttrpcsequenceextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.Rpc.MqttRpcSequenceExtensions</code></summary>

```text
public static class MqttRpcSequenceExtensions
extension(IObservable<IMqttClient> clients) { public IObservable<byte[]> ExecuteRpc(TimeSpan timeout, string methodName, byte[] payload); }
extension(IObservable<IMqttClient> clients) { public IObservable<byte[]> ExecuteRpc(TimeSpan timeout, string methodName, byte[] payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<byte[]> ExecuteRpc(TimeSpan timeout, string methodName, byte[] payload); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<byte[]> ExecuteRpc(TimeSpan timeout, string methodName, byte[] payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
```
</details>

<a id="api-mqttnet-rx-extensions-rpc-mqttrpctimeoutextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.Rpc.MqttRpcTimeoutExtensions</code></summary>

```text
public static class MqttRpcTimeoutExtensions
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(TimeSpan timeout, string methodName, byte[] payload); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(TimeSpan timeout, string methodName, byte[] payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(TimeSpan timeout, string methodName, byte[] payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(TimeSpan timeout, string methodName, string payload); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(TimeSpan timeout, string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservableAsync<byte[]> ObserveExecute(TimeSpan timeout, string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
extension(IMqttRpcClient client) { public IObservableAsync<string> ObserveExecuteString(TimeSpan timeout, string methodName, string payload); }
extension(IMqttRpcClient client) { public IObservableAsync<string> ObserveExecuteString(TimeSpan timeout, string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttRpcClient client) { public IObservableAsync<string> ObserveExecuteString(TimeSpan timeout, string methodName, string payload, MqttQualityOfServiceLevel qualityOfServiceLevel, IDictionary<string, object> parameters); }
```
</details>

<a id="mqttnetrxextensionstopictemplate-api"></a>
### `MQTTnet.Rx.Extensions.TopicTemplate`

<a id="api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatemessage"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.TopicTemplate.MqttTopicTemplateMessage</code></summary>

```text
public sealed record MqttTopicTemplateMessage(MqttApplicationMessage Message, IReadOnlyDictionary<string, string> Parameters)
```
</details>

<a id="api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatemessageextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.TopicTemplate.MqttTopicTemplateMessageExtensions</code></summary>

```text
public static class MqttTopicTemplateMessageExtensions
extension(IMqttClient client) { public IObservable<MqttTopicTemplateMessage> TopicTemplateMessages(MqttTopicTemplate topicTemplate); }
extension(IMqttClient client) { public IObservable<MqttTopicTemplateMessage> TopicTemplateMessages(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttClient client) { public IObservable<MqttTopicTemplateMessage> TopicTemplateMessages(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel, bool subtree); }
extension(IMqttClient client) { public IObservableAsync<MqttTopicTemplateMessage> ObserveTopicTemplateMessages(MqttTopicTemplate topicTemplate); }
extension(IMqttClient client) { public IObservableAsync<MqttTopicTemplateMessage> ObserveTopicTemplateMessages(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IMqttClient client) { public IObservableAsync<MqttTopicTemplateMessage> ObserveTopicTemplateMessages(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel, bool subtree); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttTopicTemplateMessage> SelectTopicTemplateMessages(MqttTopicTemplate topicTemplate); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttTopicTemplateMessage> SelectTopicTemplateMessages(MqttTopicTemplate topicTemplate, bool subtree); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<IReadOnlyDictionary<string, string>> SelectTopicTemplateParameters(MqttTopicTemplate topicTemplate, bool subtree); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttTopicTemplateMessage> SelectTopicTemplateMessages(MqttTopicTemplate topicTemplate); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttTopicTemplateMessage> SelectTopicTemplateMessages(MqttTopicTemplate topicTemplate, bool subtree); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<IReadOnlyDictionary<string, string>> SelectTopicTemplateParameters(MqttTopicTemplate topicTemplate, bool subtree); }
```
</details>

<a id="api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatereactiveextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.TopicTemplate.MqttTopicTemplateReactiveExtensions</code></summary>

```text
public static class MqttTopicTemplateReactiveExtensions
extension(IMqttClient client) { public IObservable<MqttClientSubscribeResult> SubscribeTopicTemplate(MqttTopicTemplate topicTemplate); }
extension(IMqttClient client) { public IObservable<MqttClientSubscribeResult> SubscribeTopicTemplate(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel, bool noLocal, bool retainAsPublished, MqttRetainHandling retainHandling, bool subscribeTreeRoot); }
extension(IMqttClient client) { public IObservableAsync<MqttClientSubscribeResult> ObserveSubscribeTopicTemplate(MqttTopicTemplate topicTemplate); }
extension(IMqttClient client) { public IObservableAsync<MqttClientSubscribeResult> ObserveSubscribeTopicTemplate(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel, bool noLocal, bool retainAsPublished, MqttRetainHandling retainHandling, bool subscribeTreeRoot); }
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> PublishTopicTemplate(MqttTopicTemplate topicTemplate); }
extension(IMqttClient client) { public IObservable<MqttClientPublishResult> PublishTopicTemplate(MqttTopicTemplate topicTemplate, Action<MqttApplicationMessageBuilder> configure); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublishTopicTemplate(MqttTopicTemplate topicTemplate); }
extension(IMqttClient client) { public IObservableAsync<MqttClientPublishResult> ObservePublishTopicTemplate(MqttTopicTemplate topicTemplate, Action<MqttApplicationMessageBuilder> configure); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereTopicTemplate(MqttTopicTemplate topicTemplate); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<MqttApplicationMessageReceivedEventArgs> WhereTopicTemplate(MqttTopicTemplate topicTemplate, bool subtree); }
extension(IObservable<MqttApplicationMessageReceivedEventArgs> source) { public IObservable<IReadOnlyDictionary<string, string>> SelectTopicTemplateParameters(MqttTopicTemplate topicTemplate); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereTopicTemplate(MqttTopicTemplate topicTemplate); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<MqttApplicationMessageReceivedEventArgs> WhereTopicTemplate(MqttTopicTemplate topicTemplate, bool subtree); }
extension(IObservableAsync<MqttApplicationMessageReceivedEventArgs> source) { public IObservableAsync<IReadOnlyDictionary<string, string>> SelectTopicTemplateParameters(MqttTopicTemplate topicTemplate); }
extension(MqttApplicationMessage request) { public MqttApplicationMessage BuildResponseMessage(); }
extension(MqttApplicationMessage request) { public MqttApplicationMessage BuildResponseMessage(Action<MqttApplicationMessageBuilder> configure); }
extension(MqttTopicTemplate topicTemplate) { public MqttClientSubscribeOptions BuildSubscribeOptions(); }
extension(MqttTopicTemplate topicTemplate) { public MqttClientSubscribeOptions BuildSubscribeOptions(MqttQualityOfServiceLevel qualityOfServiceLevel, bool noLocal, bool retainAsPublished, MqttRetainHandling retainHandling, bool subscribeTreeRoot); }
extension(MqttTopicTemplate topicTemplate) { public MqttApplicationMessage BuildApplicationMessage(); }
extension(MqttTopicTemplate topicTemplate) { public MqttApplicationMessage BuildApplicationMessage(Action<MqttApplicationMessageBuilder> configure); }
extension(string template) { public MqttTopicTemplate TopicTemplate(); }
```
</details>

<a id="api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatesequenceextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.TopicTemplate.MqttTopicTemplateSequenceExtensions</code></summary>

```text
public static class MqttTopicTemplateSequenceExtensions
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientSubscribeResult> SubscribeTopicTemplate(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttClientPublishResult> PublishTopicTemplate(MqttTopicTemplate topicTemplate, Action<MqttApplicationMessageBuilder> configure); }
extension(IObservable<IMqttClient> clients) { public IObservable<MqttTopicTemplateMessage> TopicTemplateMessages(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientSubscribeResult> SubscribeTopicTemplate(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttClientPublishResult> PublishTopicTemplate(MqttTopicTemplate topicTemplate, Action<MqttApplicationMessageBuilder> configure); }
extension(IObservableAsync<IMqttClient> clients) { public IObservableAsync<MqttTopicTemplateMessage> TopicTemplateMessages(MqttTopicTemplate topicTemplate, MqttQualityOfServiceLevel qualityOfServiceLevel); }
```
</details>

<a id="api-mqttnet-rx-extensions-topictemplate-mqtttopictemplatesubscriptionextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Extensions.TopicTemplate.MqttTopicTemplateSubscriptionExtensions</code></summary>

```text
public static class MqttTopicTemplateSubscriptionExtensions
extension(IMqttClient client) { public IObservable<MqttClientUnsubscribeResult> UnsubscribeTopicTemplate(MqttTopicTemplate topicTemplate); }
extension(IMqttClient client) { public IObservable<MqttClientUnsubscribeResult> UnsubscribeTopicTemplate(MqttTopicTemplate topicTemplate, bool subscribeTreeRoot); }
extension(IMqttClient client) { public IObservable<MqttClientSubscribeResult> SubscribeTopicTemplates(IEnumerable<MqttTopicTemplate> topicTemplates); }
extension(IMqttClient client) { public IObservable<MqttClientSubscribeResult> SubscribeTopicTemplates(IEnumerable<MqttTopicTemplate> topicTemplates, Action<MqttTopicFilterBuilder> configure); }
extension(IMqttClient client) { public IObservableAsync<MqttClientUnsubscribeResult> ObserveUnsubscribeTopicTemplate(MqttTopicTemplate topicTemplate); }
extension(IMqttClient client) { public IObservableAsync<MqttClientUnsubscribeResult> ObserveUnsubscribeTopicTemplate(MqttTopicTemplate topicTemplate, bool subscribeTreeRoot); }
extension(IMqttClient client) { public IObservableAsync<MqttClientSubscribeResult> ObserveSubscribeTopicTemplates(IEnumerable<MqttTopicTemplate> topicTemplates); }
extension(IMqttClient client) { public IObservableAsync<MqttClientSubscribeResult> ObserveSubscribeTopicTemplates(IEnumerable<MqttTopicTemplate> topicTemplates, Action<MqttTopicFilterBuilder> configure); }
```
</details>

<a id="mqttnetrxabplc-api"></a>
### `MQTTnet.Rx.ABPlc`

<a id="api-mqttnet-rx-abplc-abplcbulkmqttextensions"></a>
<details>
<summary><code>MQTTnet.Rx.ABPlc.ABPlcBulkMqttExtensions</code></summary>

```text
public static class ABPlcBulkMqttExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishABPlcTags(string topic, IABPlcRx plc, params string[] variables); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishABPlcTags(string topic, IABPlcRx plc, Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter, params string[] variables); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeABPlcTags(string topic, IABPlcRx plc, Func<string, IReadOnlyDictionary<string, object?>> payloadParser); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeABPlcTags(string topic, IABPlcRx plc, Func<string, IReadOnlyDictionary<string, object?>> payloadParser, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishABLogicalTag(string topic, ABLogicalTagClient logicalTags, string tagName); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishABLogicalTag(string topic, ABLogicalTagClient logicalTags, string tagName, Func<LogicalTagValue, string> payloadFormatter); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeABLogicalTags(string topic, ABLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeABLogicalTags(string topic, ABLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishABPlcTags(string topic, IABPlcRx plc, params string[] variables); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishABPlcTags(string topic, IABPlcRx plc, Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter, params string[] variables); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeABPlcTags(string topic, IABPlcRx plc, Func<string, IReadOnlyDictionary<string, object?>> payloadParser); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeABPlcTags(string topic, IABPlcRx plc, Func<string, IReadOnlyDictionary<string, object?>> payloadParser, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishABLogicalTag(string topic, ABLogicalTagClient logicalTags, string tagName); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishABLogicalTag(string topic, ABLogicalTagClient logicalTags, string tagName, Func<LogicalTagValue, string> payloadFormatter); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeABLogicalTags(string topic, ABLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeABLogicalTags(string topic, ABLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishABPlcTags(string topic, IABPlcRx plc, params string[] variables); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishABPlcTags(string topic, IABPlcRx plc, Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter, params string[] variables); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeABPlcTags(string topic, IABPlcRx plc, Func<string, IReadOnlyDictionary<string, object?>> payloadParser); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeABPlcTags(string topic, IABPlcRx plc, Func<string, IReadOnlyDictionary<string, object?>> payloadParser, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishABLogicalTag(string topic, ABLogicalTagClient logicalTags, string tagName); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishABLogicalTag(string topic, ABLogicalTagClient logicalTags, string tagName, Func<LogicalTagValue, string> payloadFormatter); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeABLogicalTags(string topic, ABLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeABLogicalTags(string topic, ABLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABPlcTags(string topic, IABPlcRx plc, params string[] variables); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABPlcTags(string topic, IABPlcRx plc, Func<IReadOnlyDictionary<string, object?>, string> payloadFormatter, params string[] variables); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeABPlcTags(string topic, IABPlcRx plc, Func<string, IReadOnlyDictionary<string, object?>> payloadParser); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeABPlcTags(string topic, IABPlcRx plc, Func<string, IReadOnlyDictionary<string, object?>> payloadParser, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABLogicalTag(string topic, ABLogicalTagClient logicalTags, string tagName); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABLogicalTag(string topic, ABLogicalTagClient logicalTags, string tagName, Func<LogicalTagValue, string> payloadFormatter); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeABLogicalTags(string topic, ABLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeABLogicalTags(string topic, ABLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError); }
```
</details>

<a id="api-mqttnet-rx-abplc-applicationmessagebridgeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.ABPlc.ApplicationMessageBridgeExtensions</code></summary>

```text
public static class ApplicationMessageBridgeExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishABPlcTag<T>(string tag, IABPlcRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishABPlcTag<T>(string tag, IABPlcRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishABPlcTag<T>(string tag, IABPlcRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABPlcTag<T>(string tag, IABPlcRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
```
</details>

<a id="api-mqttnet-rx-abplc-create"></a>
<details>
<summary><code>MQTTnet.Rx.ABPlc.Create</code></summary>

```text
public static class Create
public static IObservable<MqttClientPublishResult> PublishABPlcTag<T>(IObservable<IMqttClient> client, string topic, string plcVariable, IABPlcRx plc, params T[] typeWitness);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishABPlcTag<T>(IObservable<IResilientMqttClient> client, string topic, string plcVariable, IABPlcRx plc, params T[] typeWitness);
public static IDisposable SubscribeABPlcTag<T>(IObservable<IMqttClient> client, string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory);
public static IDisposable SubscribeABPlcTag<T>(IObservable<IResilientMqttClient> client, string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory);
```
</details>

<a id="api-mqttnet-rx-abplc-createextensions"></a>
<details>
<summary><code>MQTTnet.Rx.ABPlc.CreateExtensions</code></summary>

```text
public static class CreateExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, params T[] typeWitness); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, params T[] typeWitness); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
```
</details>

<a id="api-mqttnet-rx-abplc-observableasynccreateextensionmixins"></a>
<details>
<summary><code>MQTTnet.Rx.ABPlc.ObservableAsyncCreateExtensionMixins</code></summary>

```text
public static class ObservableAsyncCreateExtensionMixins
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, params T[] typeWitness); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, params T[] typeWitness); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeABPlcTag<T>(string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
```
</details>

<a id="api-mqttnet-rx-abplc-observableasynccreateextensions"></a>
<details>
<summary><code>MQTTnet.Rx.ABPlc.ObservableAsyncCreateExtensions</code></summary>

```text
public static class ObservableAsyncCreateExtensions
public static IObservableAsync<MqttClientPublishResult> PublishABPlcTag<T>(IObservableAsync<IMqttClient> client, string topic, string plcVariable, IABPlcRx plc, params T[] typeWitness);
public static IObservableAsync<ApplicationMessageProcessedEventArgs> PublishABPlcTag<T>(IObservableAsync<IResilientMqttClient> client, string topic, string plcVariable, IABPlcRx plc, params T[] typeWitness);
public static IDisposable SubscribeABPlcTag<T>(IObservableAsync<IMqttClient> client, string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory);
public static IDisposable SubscribeABPlcTag<T>(IObservableAsync<IResilientMqttClient> client, string topic, string plcVariable, IABPlcRx plc, Func<string, T> payloadFactory);
```
</details>

<a id="mqttnetrxmitsubishi-api"></a>
### `MQTTnet.Rx.Mitsubishi`

<a id="api-mqttnet-rx-mitsubishi-applicationmessagebridgeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Mitsubishi.ApplicationMessageBridgeExtensions</code></summary>

```text
public static class ApplicationMessageBridgeExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMitsubishiTag<T>(LogicalTagKey<T> tag, MitsubishiLogicalTagClient plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMitsubishiTag<T>(LogicalTagKey<T> tag, MitsubishiLogicalTagClient plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMitsubishiTag<T>(LogicalTagKey<T> tag, MitsubishiLogicalTagClient plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMitsubishiTag<T>(LogicalTagKey<T> tag, MitsubishiLogicalTagClient plc, Func<T?, MqttApplicationMessage> messageFactory); }
```
</details>

<a id="api-mqttnet-rx-mitsubishi-mitsubishibulkmqttextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Mitsubishi.MitsubishiBulkMqttExtensions</code></summary>

```text
public static class MitsubishiBulkMqttExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeMitsubishiTags(string topic, MitsubishiLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
```
</details>

<a id="api-mqttnet-rx-mitsubishi-mitsubishimqttextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Mitsubishi.MitsubishiMqttExtensions</code></summary>

```text
public static class MitsubishiMqttExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishMitsubishiTag<T>(string topic, LogicalTagKey<T> tag, MitsubishiLogicalTagClient logicalTags, Func<T, string> payloadFormatter); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeMitsubishiTag<T>(string topic, LogicalTagKey<T> tag, MitsubishiLogicalTagClient logicalTags, Func<string, T> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishMitsubishiTag<T>(string topic, LogicalTagKey<T> tag, MitsubishiLogicalTagClient logicalTags, Func<T, string> payloadFormatter); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeMitsubishiTag<T>(string topic, LogicalTagKey<T> tag, MitsubishiLogicalTagClient logicalTags, Func<string, T> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
```
</details>

<a id="api-mqttnet-rx-mitsubishi-observableasynccreateextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Mitsubishi.ObservableAsyncCreateExtensions</code></summary>

```text
public static class ObservableAsyncCreateExtensions
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishMitsubishiTag<T>(string topic, LogicalTagKey<T> tag, MitsubishiLogicalTagClient logicalTags, Func<T, string> payloadFormatter); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeMitsubishiTag<T>(string topic, LogicalTagKey<T> tag, MitsubishiLogicalTagClient logicalTags, Func<string, T> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishMitsubishiTag<T>(string topic, LogicalTagKey<T> tag, MitsubishiLogicalTagClient logicalTags, Func<T, string> payloadFormatter); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeMitsubishiTag<T>(string topic, LogicalTagKey<T> tag, MitsubishiLogicalTagClient logicalTags, Func<string, T> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
```
</details>

<a id="mqttnetrxmodbus-api"></a>
### `MQTTnet.Rx.Modbus`

<a id="api-mqttnet-rx-modbus-create"></a>
<details>
<summary><code>MQTTnet.Rx.Modbus.Create</code></summary>

```text
public static class Create
public static IObservable<(bool Connected, Exception? Error, IModbusSerialMaster? Master)> FromSerialMaster(IModbusSerialMaster master);
public static IObservable<(bool Connected, Exception? Error, IModbusSerialMaster? Master)> FromSerialFactory(Func<IModbusSerialMaster> factory);
public static IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> FromMaster(ModbusIpMaster master);
public static IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> FromFactory(Func<ModbusIpMaster> factory);
public static IObservable<MqttClientPublishResult> PublishInputRegisters(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints);
public static IObservable<MqttClientPublishResult> PublishInputRegisters(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval);
public static IObservable<MqttClientPublishResult> PublishInputRegisters(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishInputRegisters(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishInputRegisters(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishInputRegisters(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos);
public static IObservable<MqttClientPublishResult> PublishHoldingRegisters(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints);
public static IObservable<MqttClientPublishResult> PublishHoldingRegisters(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval);
public static IObservable<MqttClientPublishResult> PublishHoldingRegisters(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishHoldingRegisters(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishHoldingRegisters(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishHoldingRegisters(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos);
public static IObservable<MqttClientPublishResult> PublishInputs(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints);
public static IObservable<MqttClientPublishResult> PublishInputs(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval);
public static IObservable<MqttClientPublishResult> PublishInputs(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishInputs(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishInputs(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishInputs(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos);
public static IObservable<MqttClientPublishResult> PublishCoils(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints);
public static IObservable<MqttClientPublishResult> PublishCoils(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval);
public static IObservable<MqttClientPublishResult> PublishCoils(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishCoils(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishCoils(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishCoils(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos);
public static IObservable<MqttClientPublishResult> PublishModbus<TPayload>(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, object? Data)> reader, string topic, Func<object, TPayload> payloadFactory) where TPayload : notnull;
public static IObservable<MqttClientPublishResult> PublishModbus<TPayload>(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, object? Data)> reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos) where TPayload : notnull;
public static IObservable<MqttClientPublishResult> PublishModbus<TPayload>(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, object? Data)> reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos, bool retain) where TPayload : notnull;
public static IObservable<ApplicationMessageProcessedEventArgs> PublishModbus<TPayload>(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, object? Data)> reader, string topic, Func<object, TPayload> payloadFactory) where TPayload : notnull;
public static IObservable<ApplicationMessageProcessedEventArgs> PublishModbus<TPayload>(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, object? Data)> reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos) where TPayload : notnull;
public static IObservable<ApplicationMessageProcessedEventArgs> PublishModbus<TPayload>(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, object? Data)> reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos, bool retain) where TPayload : notnull;
public static IDisposable SubscribeWrite<T>(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, Func<string, T> parse, Action<ModbusIpMaster, T> writer);
public static IDisposable SubscribeWrite<T>(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, Func<string, T> parse, Func<ModbusIpMaster, T, Task> writerAsync);
public static IDisposable SubscribeWrite<T>(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, Func<string, T> parse, Action<ModbusIpMaster, T> writer);
public static IDisposable SubscribeWrite<T>(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, Func<string, T> parse, Func<ModbusIpMaster, T, Task> writerAsync);
public static IDisposable SubscribeWriteSingleRegister(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, ushort> writer);
public static IDisposable SubscribeWriteSingleRegister(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, ushort> writer);
public static IDisposable SubscribeWriteMultipleRegisters(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, ushort[]> writer);
public static IDisposable SubscribeWriteMultipleRegisters(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, ushort[]> writer);
public static IDisposable SubscribeWriteSingleCoil(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, bool> writer);
public static IDisposable SubscribeWriteSingleCoil(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, bool> writer);
public static IDisposable SubscribeWriteMultipleCoils(IObservable<IMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, bool[]> writer);
public static IDisposable SubscribeWriteMultipleCoils(IObservable<IResilientMqttClient> client, IObservable<(bool Connected, Exception? Error, ModbusIpMaster? Master)> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, bool[]> writer);
[RequiresUnreferencedCode] [RequiresDynamicCode] public static string Serialize(object? value);
public static string Serialize<T>(T value, JsonTypeInfo<T> typeInfo);
[RequiresUnreferencedCode] [RequiresDynamicCode] public static T? DeSerialize<T>(string value, params T[] typeWitness);
public static T? DeSerialize<T>(string value, JsonTypeInfo<T> typeInfo);
```
</details>

<a id="api-mqttnet-rx-modbus-createextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Modbus.CreateExtensions</code></summary>

```text
public static class CreateExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishModbusMessages<TReading>(IObservable<TReading> reader, Func<TReading, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishModbusMessages<TReading>(IObservable<TReading> reader, Func<TReading, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishModbusMessages<TReading>(IObservableAsync<TReading> reader, Func<TReading, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishModbusMessages<TReading>(IObservableAsync<TReading> reader, Func<TReading, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishInputRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishInputRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishInputRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishInputRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishHoldingRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishHoldingRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishHoldingRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishHoldingRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishInputs(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishInputs(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishInputs(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishInputs(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishModbus<TPayload>(IObservable<ModbusReaderState> reader, string topic, Func<object, TPayload> payloadFactory) where TPayload : notnull; }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishModbus<TPayload>(IObservable<ModbusReaderState> reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos) where TPayload : notnull; }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishModbus<TPayload>(IObservable<ModbusReaderState> reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos, bool retain) where TPayload : notnull; }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWrite<T>(IObservable<ModbusMasterState> modbus, string topic, Func<string, T> parse, Action<ModbusIpMaster, T> writer); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWrite<T>(IObservable<ModbusMasterState> modbus, string topic, Func<string, T> parse, Action<ModbusIpMaster, T> writer, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWrite<T>(IObservable<ModbusMasterState> modbus, string topic, Func<string, T> parse, Func<ModbusIpMaster, T, Task> writerAsync); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWrite<T>(IObservable<ModbusMasterState> modbus, string topic, Func<string, T> parse, Func<ModbusIpMaster, T, Task> writerAsync, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWriteSingleRegister(IObservable<ModbusMasterState> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, ushort> writer); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWriteSingleRegister(IObservable<ModbusMasterState> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, ushort> writer, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWriteMultipleRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, ushort[]> writer); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWriteMultipleRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, ushort[]> writer, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWriteSingleCoil(IObservable<ModbusMasterState> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, bool> writer); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWriteSingleCoil(IObservable<ModbusMasterState> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, bool> writer, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWriteMultipleCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, bool[]> writer); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeWriteMultipleCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, bool[]> writer, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishInputRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishInputRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishInputRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishInputRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishHoldingRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishHoldingRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishHoldingRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishHoldingRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishInputs(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishInputs(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishInputs(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishInputs(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishModbus<TPayload>(IObservable<ModbusReaderState> reader, string topic, Func<object, TPayload> payloadFactory) where TPayload : notnull; }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishModbus<TPayload>(IObservable<ModbusReaderState> reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos) where TPayload : notnull; }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishModbus<TPayload>(IObservable<ModbusReaderState> reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos, bool retain) where TPayload : notnull; }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWrite<T>(IObservable<ModbusMasterState> modbus, string topic, Func<string, T> parse, Action<ModbusIpMaster, T> writer); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWrite<T>(IObservable<ModbusMasterState> modbus, string topic, Func<string, T> parse, Action<ModbusIpMaster, T> writer, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWrite<T>(IObservable<ModbusMasterState> modbus, string topic, Func<string, T> parse, Func<ModbusIpMaster, T, Task> writerAsync); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWrite<T>(IObservable<ModbusMasterState> modbus, string topic, Func<string, T> parse, Func<ModbusIpMaster, T, Task> writerAsync, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWriteSingleRegister(IObservable<ModbusMasterState> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, ushort> writer); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWriteSingleRegister(IObservable<ModbusMasterState> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, ushort> writer, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWriteMultipleRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, ushort[]> writer); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWriteMultipleRegisters(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, ushort[]> writer, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWriteSingleCoil(IObservable<ModbusMasterState> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, bool> writer); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWriteSingleCoil(IObservable<ModbusMasterState> modbus, string topic, ushort address, Action<ModbusIpMaster, ushort, bool> writer, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWriteMultipleCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, bool[]> writer); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeWriteMultipleCoils(IObservable<ModbusMasterState> modbus, string topic, ushort startAddress, Action<ModbusIpMaster, ushort, bool[]> writer, Action<Exception>? onError); }
```
</details>

<a id="api-mqttnet-rx-modbus-modbuspollingextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Modbus.ModbusPollingExtensions</code></summary>

```text
public static class ModbusPollingExtensions
extension<TMaster>(IObservable<(bool Connected, Exception? Error, TMaster? Master)> modbus) where TMaster : class, IModbusMaster { public IObservable<TData> Poll<TData>(Func<TMaster, Task<TData>> readAsync, TimeSpan interval); }
extension<TMaster>(IObservable<(bool Connected, Exception? Error, TMaster? Master)> modbus) where TMaster : class, IModbusMaster { public IObservable<TData> Poll<TData>(Func<TMaster, Task<TData>> readAsync, TimeSpan interval, Action<Exception>? onError); }
extension<TMaster>(IObservableAsync<(bool Connected, Exception? Error, TMaster? Master)> modbus) where TMaster : class, IModbusMaster { public IObservableAsync<TData> Poll<TData>(Func<TMaster, Task<TData>> readAsync, TimeSpan interval); }
extension<TMaster>(IObservableAsync<(bool Connected, Exception? Error, TMaster? Master)> modbus) where TMaster : class, IModbusMaster { public IObservableAsync<TData> Poll<TData>(Func<TMaster, Task<TData>> readAsync, TimeSpan interval, Action<Exception>? onError); }
```
</details>

<a id="api-mqttnet-rx-modbus-observableasynccreateextensionmixins"></a>
<details>
<summary><code>MQTTnet.Rx.Modbus.ObservableAsyncCreateExtensionMixins</code></summary>

```text
public static class ObservableAsyncCreateExtensionMixins
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishInputRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishInputRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishInputRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishInputRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishHoldingRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishHoldingRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishHoldingRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishHoldingRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishInputs(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishInputs(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishInputs(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishInputs(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishCoils(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishCoils(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishCoils(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishCoils(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishModbus<TPayload>(ModbusReaderSignal reader, string topic, Func<object, TPayload> payloadFactory) where TPayload : notnull; }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishModbus<TPayload>(ModbusReaderSignal reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos) where TPayload : notnull; }
extension(IObservableAsync<IResilientMqttClient> client) { public ResilientResult PublishModbus<TPayload>(ModbusReaderSignal reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos, bool retain) where TPayload : notnull; }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishInputRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishInputRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishInputRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishInputRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishHoldingRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishHoldingRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishHoldingRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishHoldingRegisters(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishInputs(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishInputs(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishInputs(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishInputs(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishCoils(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishCoils(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishCoils(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishCoils(ModbusMasterSignal modbus, string topic, ushort startAddress, ushort numberOfPoints, double interval, MqttQualityOfServiceLevel qos, bool retain); }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishModbus<TPayload>(ModbusReaderSignal reader, string topic, Func<object, TPayload> payloadFactory) where TPayload : notnull; }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishModbus<TPayload>(ModbusReaderSignal reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos) where TPayload : notnull; }
extension(IObservableAsync<IMqttClient> client) { public PublishResult PublishModbus<TPayload>(ModbusReaderSignal reader, string topic, Func<object, TPayload> payloadFactory, MqttQualityOfServiceLevel qos, bool retain) where TPayload : notnull; }
```
</details>

<a id="api-mqttnet-rx-modbus-observableasynccreateextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Modbus.ObservableAsyncCreateExtensions</code></summary>

```text
public static class ObservableAsyncCreateExtensions
public static Func<ModbusIpMaster, IObservableAsync<(bool Connected, Exception? Error, ModbusIpMaster? Master)>> FromMasterAsync { get; }
public static Func<Func<ModbusIpMaster>, IObservableAsync<(bool Connected, Exception? Error, ModbusIpMaster? Master)>> FromFactoryAsync { get; }
extension(IModbusSerialMaster master) { public IObservableAsync<(bool Connected, Exception? Error, IModbusSerialMaster? Master)> FromSerialMaster(); }
public static IObservableAsync<(bool Connected, Exception? Error, IModbusSerialMaster? Master)> FromSerialFactory(Func<IModbusSerialMaster> factory);
```
</details>

<a id="api-mqttnet-rx-modbus-serializationextensions"></a>
<details>
<summary><code>MQTTnet.Rx.Modbus.SerializationExtensions</code></summary>

```text
public static class SerializationExtensions
extension<T>(T value) { public string Serialize(JsonTypeInfo<T> typeInfo); }
extension(object? value) { [RequiresUnreferencedCode] [RequiresDynamicCode] public string Serialize(); }
extension(string value) { [RequiresUnreferencedCode] [RequiresDynamicCode] public T? DeSerialize<T>(params T[] typeWitness); }
extension(string value) { public T? DeSerialize<T>(JsonTypeInfo<T> typeInfo); }
```
</details>

<a id="mqttnetrxomronplc-api"></a>
### `MQTTnet.Rx.OmronPlc`

<a id="api-mqttnet-rx-omronplc-applicationmessagebridgeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.OmronPlc.ApplicationMessageBridgeExtensions</code></summary>

```text
public static class ApplicationMessageBridgeExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishOmronPlcTag<T>(LogicalTagKey<T> tag, IOmronPlcRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishOmronPlcTag<T>(LogicalTagKey<T> tag, IOmronPlcRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishOmronPlcTag<T>(LogicalTagKey<T> tag, IOmronPlcRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishOmronPlcTag<T>(LogicalTagKey<T> tag, IOmronPlcRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
```
</details>

<a id="api-mqttnet-rx-omronplc-observableasynccreateextensions"></a>
<details>
<summary><code>MQTTnet.Rx.OmronPlc.ObservableAsyncCreateExtensions</code></summary>

```text
public static class ObservableAsyncCreateExtensions
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
```
</details>

<a id="api-mqttnet-rx-omronplc-omronorderedwriteextensions"></a>
<details>
<summary><code>MQTTnet.Rx.OmronPlc.OmronOrderedWriteExtensions</code></summary>

```text
public static class OmronOrderedWriteExtensions
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeOmronPlcTagOrdered<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory, Action<Exception> onError, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeOmronPlcTagOrdered<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory, Action<Exception> onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeOmronPlcTagOrdered<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory, Action<Exception> onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeOmronPlcTagOrdered<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory, Action<Exception> onError, CancellationToken cancellationToken); }
```
</details>

<a id="api-mqttnet-rx-omronplc-omronplcbulkmqttextensions"></a>
<details>
<summary><code>MQTTnet.Rx.OmronPlc.OmronPlcBulkMqttExtensions</code></summary>

```text
public static class OmronPlcBulkMqttExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, CancellationToken cancellationToken); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, CancellationToken cancellationToken); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeOmronLogicalTags(string topic, OmronLogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
```
</details>

<a id="api-mqttnet-rx-omronplc-omronplccreateextensions"></a>
<details>
<summary><code>MQTTnet.Rx.OmronPlc.OmronPlcCreateExtensions</code></summary>

```text
public static class OmronPlcCreateExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeOmronPlcTag<T>(string topic, LogicalTagKey<T> tag, IOmronPlcRx plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
```
</details>

<a id="mqttnetrxs7plc-api"></a>
### `MQTTnet.Rx.S7Plc`

<a id="api-mqttnet-rx-s7plc-applicationmessagebridgeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.S7Plc.ApplicationMessageBridgeExtensions</code></summary>

```text
public static class ApplicationMessageBridgeExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishS7PlcTag<T>(LogicalTagKey<T> tag, IRxS7 plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishS7PlcTag<T>(LogicalTagKey<T> tag, IRxS7 plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishS7PlcTag<T>(LogicalTagKey<T> tag, IRxS7 plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishS7PlcTag<T>(LogicalTagKey<T> tag, IRxS7 plc, Func<T?, MqttApplicationMessage> messageFactory); }
```
</details>

<a id="api-mqttnet-rx-s7plc-create"></a>
<details>
<summary><code>MQTTnet.Rx.S7Plc.Create</code></summary>

```text
public static class Create
public static IObservable<MqttClientPublishResult> PublishS7PlcTag<T>(IObservable<IMqttClient> client, string topic, string plcVariable, IRxS7 plc, params T[] typeWitness);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishS7PlcTag<T>(IObservable<IResilientMqttClient> client, string topic, string plcVariable, IRxS7 plc, params T[] typeWitness);
public static void SubscribeS7PlcTag<T>(IObservable<IMqttClient> client, string topic, string plcVariable, IRxS7 plc, Func<string, T> payloadFactory);
public static void SubscribeS7PlcTag<T>(IObservable<IResilientMqttClient> client, string topic, string plcVariable, IRxS7 plc, Func<string, T> payloadFactory);
```
</details>

<a id="api-mqttnet-rx-s7plc-observableasynccreateextensions"></a>
<details>
<summary><code>MQTTnet.Rx.S7Plc.ObservableAsyncCreateExtensions</code></summary>

```text
public static class ObservableAsyncCreateExtensions
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc, Func<string, T> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc, Func<string, T> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
```
</details>

<a id="api-mqttnet-rx-s7plc-s7plcbulkmqttextensions"></a>
<details>
<summary><code>MQTTnet.Rx.S7Plc.S7PlcBulkMqttExtensions</code></summary>

```text
public static class S7PlcBulkMqttExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishS7PlcTags<T>(string topic, IRxS7 plc, T typeWitness, params string[] variables); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishS7PlcTags<T>(string topic, IRxS7 plc, T typeWitness, Func<IReadOnlyDictionary<string, T?>, string> payloadFormatter, params string[] variables); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeS7PlcTags<T>(string topic, IRxS7 plc, Func<string, IReadOnlyDictionary<string, T>> payloadParser, CancellationToken cancellationToken); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeS7PlcTags<T>(string topic, IRxS7 plc, Func<string, IReadOnlyDictionary<string, T>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishS7LogicalTags(string topic, S7LogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, CancellationToken cancellationToken); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishS7PlcTags<T>(string topic, IRxS7 plc, T typeWitness, params string[] variables); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishS7PlcTags<T>(string topic, IRxS7 plc, T typeWitness, Func<IReadOnlyDictionary<string, T?>, string> payloadFormatter, params string[] variables); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeS7PlcTags<T>(string topic, IRxS7 plc, Func<string, IReadOnlyDictionary<string, T>> payloadParser, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeS7PlcTags<T>(string topic, IRxS7 plc, Func<string, IReadOnlyDictionary<string, T>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishS7LogicalTags(string topic, S7LogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, CancellationToken cancellationToken); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishS7PlcTags<T>(string topic, IRxS7 plc, T typeWitness, params string[] variables); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishS7PlcTags<T>(string topic, IRxS7 plc, T typeWitness, Func<IReadOnlyDictionary<string, T?>, string> payloadFormatter, params string[] variables); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeS7PlcTags<T>(string topic, IRxS7 plc, Func<string, IReadOnlyDictionary<string, T>> payloadParser, CancellationToken cancellationToken); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeS7PlcTags<T>(string topic, IRxS7 plc, Func<string, IReadOnlyDictionary<string, T>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishS7LogicalTags(string topic, S7LogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, CancellationToken cancellationToken); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishS7PlcTags<T>(string topic, IRxS7 plc, T typeWitness, params string[] variables); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishS7PlcTags<T>(string topic, IRxS7 plc, T typeWitness, Func<IReadOnlyDictionary<string, T?>, string> payloadFormatter, params string[] variables); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeS7PlcTags<T>(string topic, IRxS7 plc, Func<string, IReadOnlyDictionary<string, T>> payloadParser, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeS7PlcTags<T>(string topic, IRxS7 plc, Func<string, IReadOnlyDictionary<string, T>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishS7LogicalTags(string topic, S7LogicalTagClient logicalTags, params string[] tagNames); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<LogicalTagValue, string> payloadFormatter, params string[] tagNames); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, CancellationToken cancellationToken); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeS7LogicalTags(string topic, S7LogicalTagClient logicalTags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadParser, Action<Exception>? onError, CancellationToken cancellationToken); }
```
</details>

<a id="api-mqttnet-rx-s7plc-s7plcextensions"></a>
<details>
<summary><code>MQTTnet.Rx.S7Plc.S7PlcExtensions</code></summary>

```text
public static class S7PlcExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc, Func<string, T> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc, Func<string, T> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeS7PlcTag<T>(string topic, LogicalTagKey<T> tag, IRxS7 plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
```
</details>

<a id="mqttnetrxserialport-api"></a>
### `MQTTnet.Rx.SerialPort`

<a id="api-mqttnet-rx-serialport-create"></a>
<details>
<summary><code>MQTTnet.Rx.SerialPort.Create</code></summary>

```text
public static class Create
public static IObservable<MqttClientPublishResult> PublishSerialPort(IObservable<IMqttClient> client, string topic, ISerialPortRx serialPort, IObservable<char> startsWith, IObservable<char> endsWith, int timeOut);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPort(IObservable<IResilientMqttClient> client, string topic, ISerialPortRx serialPort, IObservable<char> startsWith, IObservable<char> endsWith, int timeOut);
public static IDisposable SubscribeSerialPortWriteLine(IObservable<IMqttClient> client, string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory);
public static IDisposable SubscribeSerialPortWriteLine(IObservable<IResilientMqttClient> client, string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory);
public static IDisposable SubscribeSerialPortWrite(IObservable<IMqttClient> client, string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory);
public static IDisposable SubscribeSerialPortWrite(IObservable<IMqttClient> client, string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory);
public static IDisposable SubscribeSerialPortWrite(IObservable<IResilientMqttClient> client, string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory);
public static IDisposable SubscribeSerialPortWrite(IObservable<IResilientMqttClient> client, string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory);
```
</details>

<a id="api-mqttnet-rx-serialport-observableasynccreateextensions"></a>
<details>
<summary><code>MQTTnet.Rx.SerialPort.ObservableAsyncCreateExtensions</code></summary>

```text
public static class ObservableAsyncCreateExtensions
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPort(string topic, ISerialPortRx serialPort, IObservableAsync<char> startsWith, IObservableAsync<char> endsWith, int timeOut); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeSerialPortWriteLine(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeSerialPortWriteLine(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPortLines(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPortBytes(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPortBytes(string topic, ISerialPortRx serialPort, Func<byte, string> payloadFormatter); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPortErrors(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPortErrors(string topic, ISerialPortRx serialPort, Func<Exception, string> payloadFormatter); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPortOpenState(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPort(string topic, ISerialPortRx serialPort, IObservableAsync<char> startsWith, IObservableAsync<char> endsWith, int timeOut); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWriteLine(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWriteLine(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPortLines(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPortBytes(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPortBytes(string topic, ISerialPortRx serialPort, Func<byte, string> payloadFormatter); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPortErrors(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPortErrors(string topic, ISerialPortRx serialPort, Func<Exception, string> payloadFormatter); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPortOpenState(string topic, ISerialPortRx serialPort); }
```
</details>

<a id="api-mqttnet-rx-serialport-serialportapplicationmessageextensions"></a>
<details>
<summary><code>MQTTnet.Rx.SerialPort.SerialPortApplicationMessageExtensions</code></summary>

```text
public static class SerialPortApplicationMessageExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPortMessages<T>(ISerialPortRx serialPort, Func<ISerialPortRx, IObservable<T>> sourceFactory, Func<T, MqttApplicationMessage> messageFactory); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPort(ISerialPortRx serialPort, IObservable<char> startsWith, IObservable<char> endsWith, int timeOut, Func<string, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortMessages<T>(ISerialPortRx serialPort, Func<ISerialPortRx, IObservable<T>> sourceFactory, Func<T, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPort(ISerialPortRx serialPort, IObservable<char> startsWith, IObservable<char> endsWith, int timeOut, Func<string, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPortMessages<T>(ISerialPortRx serialPort, Func<ISerialPortRx, IObservable<T>> sourceFactory, Func<T, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPort(ISerialPortRx serialPort, IObservableAsync<char> startsWith, IObservableAsync<char> endsWith, int timeOut, Func<string, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPortMessages<T>(ISerialPortRx serialPort, Func<ISerialPortRx, IObservable<T>> sourceFactory, Func<T, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPort(ISerialPortRx serialPort, IObservableAsync<char> startsWith, IObservableAsync<char> endsWith, int timeOut, Func<string, MqttApplicationMessage> messageFactory); }
```
</details>

<a id="api-mqttnet-rx-serialport-serialportbinarymqttextensions"></a>
<details>
<summary><code>MQTTnet.Rx.SerialPort.SerialPortBinaryMqttExtensions</code></summary>

```text
public static class SerialPortBinaryMqttExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPortReceiveCount(string topic, IPortRx serialPort); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeSerialPortWriteBytes(string topic, ISerialPortRx serialPort); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeSerialPortWriteBytes(string topic, ISerialPortRx serialPort, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortReceiveCount(string topic, IPortRx serialPort); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWriteBytes(string topic, ISerialPortRx serialPort); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWriteBytes(string topic, ISerialPortRx serialPort, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishSerialPortReceiveCount(string topic, IPortRx serialPort); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeSerialPortWriteBytes(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeSerialPortWriteBytes(string topic, ISerialPortRx serialPort, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishSerialPortReceiveCount(string topic, IPortRx serialPort); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWriteBytes(string topic, ISerialPortRx serialPort); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWriteBytes(string topic, ISerialPortRx serialPort, Action<Exception>? onError); }
```
</details>

<a id="api-mqttnet-rx-serialport-serialportmqttextensions"></a>
<details>
<summary><code>MQTTnet.Rx.SerialPort.SerialPortMqttExtensions</code></summary>

```text
public static class SerialPortMqttExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPort(string topic, ISerialPortRx serialPort, IObservable<char> startsWith, IObservable<char> endsWith, int timeOut); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeSerialPortWriteLine(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeSerialPortWriteLine(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPortLines(string topic, ISerialPortRx serialPort); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPortBytes(string topic, ISerialPortRx serialPort); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPortBytes(string topic, ISerialPortRx serialPort, Func<byte, string> payloadFormatter); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPortErrors(string topic, ISerialPortRx serialPort); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPortErrors(string topic, ISerialPortRx serialPort, Func<Exception, string> payloadFormatter); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishSerialPortOpenState(string topic, ISerialPortRx serialPort); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPort(string topic, ISerialPortRx serialPort, IObservable<char> startsWith, IObservable<char> endsWith, int timeOut); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWriteLine(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWriteLine(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, string> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeSerialPortWrite(string topic, ISerialPortRx serialPort, Func<string, byte[]> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortLines(string topic, ISerialPortRx serialPort); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortBytes(string topic, ISerialPortRx serialPort); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortBytes(string topic, ISerialPortRx serialPort, Func<byte, string> payloadFormatter); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortErrors(string topic, ISerialPortRx serialPort); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortErrors(string topic, ISerialPortRx serialPort, Func<Exception, string> payloadFormatter); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishSerialPortOpenState(string topic, ISerialPortRx serialPort); }
```
</details>

<a id="mqttnetrxtwincat-api"></a>
### `MQTTnet.Rx.TwinCAT`

<a id="api-mqttnet-rx-twincat-applicationmessagebridgeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.TwinCAT.ApplicationMessageBridgeExtensions</code></summary>

```text
public static class ApplicationMessageBridgeExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcTag<T>(string tag, IHashTableRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(string tag, IHashTableRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcTag<T>(string tag, IHashTableRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(string tag, IHashTableRx plc, Func<T?, MqttApplicationMessage> messageFactory); }
```
</details>

<a id="api-mqttnet-rx-twincat-create"></a>
<details>
<summary><code>MQTTnet.Rx.TwinCAT.Create</code></summary>

```text
public static class Create
public static IObservable<MqttClientPublishResult> PublishTcPlcTag<T>(IObservable<IMqttClient> client, string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness);
public static IObservable<MqttClientPublishResult> PublishTcPlcTag<T>(IObservable<IMqttClient> client, string topic, string plcVariable, IHashTableRx plc, params T[] typeWitness);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(IObservable<IResilientMqttClient> client, string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness);
public static IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(IObservable<IResilientMqttClient> client, string topic, string plcVariable, IHashTableRx plc, params T[] typeWitness);
public static void SubscribeTcTag<T>(IObservable<IMqttClient> client, string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory);
public static void SubscribeTcTag<T>(IObservable<IResilientMqttClient> client, string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory);
```
</details>

<a id="api-mqttnet-rx-twincat-createextensions"></a>
<details>
<summary><code>MQTTnet.Rx.TwinCAT.CreateExtensions</code></summary>

```text
public static class CreateExtensions
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, JsonTypeInfo<T> payloadTypeInfo); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, IRxTcAdsClient plc, JsonTypeInfo<T> payloadTypeInfo); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, JsonTypeInfo<T> payloadTypeInfo); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, IRxTcAdsClient plc, JsonTypeInfo<T> payloadTypeInfo); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, string id, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcStructMember<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { [RequiresUnreferencedCode] public IDisposable SubscribeTcStructWrite<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory, Action<Exception>? onError, TimeSpan writeTimeout); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory, Action<Exception>? onError, TimeSpan writeTimeout); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, string id, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcStructMember<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { [RequiresUnreferencedCode] public IDisposable SubscribeTcStructWrite<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory, Action<Exception>? onError, TimeSpan writeTimeout); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory, Action<Exception>? onError); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory, Action<Exception>? onError, TimeSpan writeTimeout); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, string id, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, int arrayLength, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, int arrayLength, string id, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcPlcTag<T>(string topic, string plcVariable, IHashTableRx plc, params T[] typeWitness); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcStructMember<T>(string topic, string memberName, HashTableRx structure, params T[] typeWitness); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, string id, Func<string, T> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcStructMember<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory); }
extension(IObservable<IMqttClient> client) { [RequiresUnreferencedCode] public IDisposable SubscribeTcStructWrite<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcLogicalTags(string topic, IReadOnlyCollection<string> tagNames, TwinCatLogicalTagClient tags, Func<LogicalTagValue, string> payloadFormatter); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcLogicalTagReads(string topic, IReadOnlyCollection<string> tagNames, TwinCatLogicalTagClient tags, Func<TagOperationResult<LogicalTagValue>, string> payloadFormatter); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory); }
extension(IObservable<IMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, string id, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, int arrayLength, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, int arrayLength, string id, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(string topic, string plcVariable, IHashTableRx plc, params T[] typeWitness); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcStructMember<T>(string topic, string memberName, HashTableRx structure, params T[] typeWitness); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, string id, Func<string, T> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcStructMember<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { [RequiresUnreferencedCode] public IDisposable SubscribeTcStructWrite<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcLogicalTags(string topic, IReadOnlyCollection<string> tagNames, TwinCatLogicalTagClient tags, Func<LogicalTagValue, string> payloadFormatter); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcLogicalTagReads(string topic, IReadOnlyCollection<string> tagNames, TwinCatLogicalTagClient tags, Func<TagOperationResult<LogicalTagValue>, string> payloadFormatter); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory); }
extension(IObservable<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory); }
```
</details>

<a id="api-mqttnet-rx-twincat-observableasynccreateextensions"></a>
<details>
<summary><code>MQTTnet.Rx.TwinCAT.ObservableAsyncCreateExtensions</code></summary>

```text
public static class ObservableAsyncCreateExtensions
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, JsonTypeInfo<T> payloadTypeInfo); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, IRxTcAdsClient plc, JsonTypeInfo<T> payloadTypeInfo); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, JsonTypeInfo<T> payloadTypeInfo); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, IRxTcAdsClient plc, JsonTypeInfo<T> payloadTypeInfo); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, string id, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcStructMember<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { [RequiresUnreferencedCode] public IDisposable SubscribeTcStructWrite<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory, Action<Exception>? onError, TimeSpan writeTimeout); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory, Action<Exception>? onError, TimeSpan writeTimeout); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, string id, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcStructMember<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { [RequiresUnreferencedCode] public IDisposable SubscribeTcStructWrite<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory, Action<Exception>? onError, TimeSpan writeTimeout); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory, Action<Exception>? onError); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory, Action<Exception>? onError, TimeSpan writeTimeout); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, string id, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, int arrayLength, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcRead<T>(string topic, string plcVariable, int arrayLength, string id, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcPlcTag<T>(string topic, string plcVariable, IHashTableRx plc, params T[] typeWitness); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcStructMember<T>(string topic, string memberName, HashTableRx structure, params T[] typeWitness); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, string id, Func<string, T> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcStructMember<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { [RequiresUnreferencedCode] public IDisposable SubscribeTcStructWrite<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcLogicalTags(string topic, IReadOnlyCollection<string> tagNames, TwinCatLogicalTagClient tags, Func<LogicalTagValue, string> payloadFormatter); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcLogicalTagReads(string topic, IReadOnlyCollection<string> tagNames, TwinCatLogicalTagClient tags, Func<TagOperationResult<LogicalTagValue>, string> payloadFormatter); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory); }
extension(IObservableAsync<IMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, string id, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, int arrayLength, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcRead<T>(string topic, string plcVariable, int arrayLength, string id, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, params T[] typeWitness); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcPlcTag<T>(string topic, string plcVariable, IHashTableRx plc, params T[] typeWitness); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcStructMember<T>(string topic, string memberName, HashTableRx structure, params T[] typeWitness); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, Func<string, T> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcTag<T>(string topic, string plcVariable, IRxTcAdsClient plc, string id, Func<string, T> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcStructMember<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { [RequiresUnreferencedCode] public IDisposable SubscribeTcStructWrite<T>(string topic, string memberName, HashTableRx structure, Func<string, T> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcLogicalTags(string topic, IReadOnlyCollection<string> tagNames, TwinCatLogicalTagClient tags, Func<LogicalTagValue, string> payloadFormatter); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcLogicalTagReads(string topic, IReadOnlyCollection<string> tagNames, TwinCatLogicalTagClient tags, Func<TagOperationResult<LogicalTagValue>, string> payloadFormatter); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTag<T>(string topic, string tagName, TwinCatLogicalTagClient tags, Func<string, T> payloadFactory); }
extension(IObservableAsync<IResilientMqttClient> client) { public IDisposable SubscribeTcLogicalTags(string topic, TwinCatLogicalTagClient tags, Func<string, IReadOnlyCollection<LogicalTagValue>> payloadFactory); }
```
</details>

<a id="api-mqttnet-rx-twincat-twincatstructurebridgeextensions"></a>
<details>
<summary><code>MQTTnet.Rx.TwinCAT.TwinCatStructureBridgeExtensions</code></summary>

```text
public static class TwinCatStructureBridgeExtensions
extension(HashTableRx structure) { public IObservable<(string Topic, string Payload)> ObserveTcStructureMessages(TwinCatStructureOptions options); }
extension(IObservable<IMqttClient> client) { public IObservable<MqttClientPublishResult> PublishTcStructure(HashTableRx structure, TwinCatStructureOptions options); }
extension(IObservable<IMqttClient> client) { [RequiresUnreferencedCode] [RequiresDynamicCode] public IDisposable PublishTcStructure(TwinCatStructureOptions options, Func<IRxTcAdsClient> adsClientFactory); }
extension(IObservable<IResilientMqttClient> client) { public IObservable<ApplicationMessageProcessedEventArgs> PublishTcStructure(HashTableRx structure, TwinCatStructureOptions options); }
extension(IObservable<IResilientMqttClient> client) { [RequiresUnreferencedCode] [RequiresDynamicCode] public IDisposable PublishTcStructure(TwinCatStructureOptions options, Func<IRxTcAdsClient> adsClientFactory); }
extension(IObservableAsync<IMqttClient> client) { public IObservableAsync<MqttClientPublishResult> PublishTcStructure(HashTableRx structure, TwinCatStructureOptions options); }
extension(IObservableAsync<IResilientMqttClient> client) { public IObservableAsync<ApplicationMessageProcessedEventArgs> PublishTcStructure(HashTableRx structure, TwinCatStructureOptions options); }
extension(string key) { public bool IsTcStructureMember(string memberName); }
```
</details>

<a id="api-mqttnet-rx-twincat-twincatstructureoptions"></a>
<details>
<summary><code>MQTTnet.Rx.TwinCAT.TwinCatStructureOptions</code></summary>

```text
public class TwinCatStructureOptions
public string AmsNetId { get; set; } = string.Empty;
public int AdsPort { get; set; } = 851;
public string PlcVariable { get; set; } = string.Empty;
public string TopicPrefix { get; set; } = string.Empty;
public MqttQualityOfServiceLevel QualityOfService { get; set; } = MqttQualityOfServiceLevel.AtLeastOnce;
public bool Retain { get; set; } = true;
public TimeSpan? RepublishInterval { get; set; }
public Func<string, bool>? MemberFilter { get; set; }
public Func<string, string, string>? TopicFactory { get; set; }
public Func<TwinCatStructureValue, string>? PayloadFormatter { get; set; }
public Action<Exception>? ErrorHandler { get; set; }
public Action<HashTableRx>? StructureLinked { get; set; }
```
</details>

<a id="api-mqttnet-rx-twincat-twincatstructurevalue"></a>
<details>
<summary><code>MQTTnet.Rx.TwinCAT.TwinCatStructureValue</code></summary>

```text
public readonly record struct TwinCatStructureValue(string MemberName, string Topic, object? Value)
```
</details>

<!-- PUBLIC_API_END -->

## Bulk and structured industrial data

The industrial bridges accept raw and resilient MQTT client streams, with corresponding asynchronous observable overloads. Keep each returned subscription for as long as the bridge should run and dispose it to stop forwarding data.

| Package | Publishing from the driver | Writing received MQTT values |
| --- | --- | --- |
| ABPlc | `PublishABPlcTags` uses the driver's multi-variable observation; `PublishABLogicalTag` observes registered logical tags. | `SubscribeABPlcTags` writes variable maps; `SubscribeABLogicalTags` writes logical-tag batches. |
| S7Plc | `PublishS7PlcTags` exposes optimized batch reads; `PublishS7LogicalTags` publishes logical-tag batches. | `SubscribeS7PlcTags` and `SubscribeS7LogicalTags` expose their matching batch write paths. |
| OmronPlc | `PublishOmronLogicalTags` publishes batches from the logical-tag client. | `SubscribeOmronLogicalTags` writes parsed logical-tag batches. |
| Mitsubishi | `PublishMitsubishiTags` publishes logical-tag batches. | `SubscribeMitsubishiTags` writes parsed batches. |
| Modbus | `PublishInputRegisters`, `PublishHoldingRegisters`, `PublishInputs` and `PublishCoils` publish register or bit ranges. `Poll` reads anything else. | `SubscribeWriteSingleRegister`, `SubscribeWriteMultipleRegisters`, `SubscribeWriteSingleCoil` and `SubscribeWriteMultipleCoils` expose matching writes; `SubscribeWrite` accepts custom operations. |
| TwinCAT | `PublishTcPlcRead` supports ADS reads, correlation IDs and array lengths; `PublishTcStructMember` observes a structured member; `PublishTcLogicalTags` and `PublishTcLogicalTagReads` expose logical operations. | `SubscribeTcTag`, `SubscribeTcStructMember`, `SubscribeTcStructWrite` and `SubscribeTcLogicalTags` support individual, structured and batch updates. |
| SerialPort | Line, byte, error and open-state streams supplement the existing framed-message publisher. | Existing text, line and binary write subscriptions use caller-supplied payload conversion. |

Bulk publishers offer payload formatters so the MQTT representation can match the consuming application's schema. The default formats are described in [Payload formats](#payload-formats). Write bridges take payload parsers so driver-specific value types are preserved, and report failures as described in [Failure handling](#failure-handling). Configure logical tags and driver connections through the underlying IoT libraries before attaching a bridge. Hardware connection ownership remains with the application.

TwinCAT complex values serialize as JSON, including arrays and public fields on ADS structures. Existing scalar boolean and character payloads retain their text representation; numbers use invariant culture. Multidimensional arrays need a payload formatter. A structure created through the driver's `TwinCatStructureExtensions.CreateStruct` carries its ADS connection metadata: `SubscribeTcStructWrite` edits the driver's cloned structure and writes it through that connection. An unattached `HashTableRx` is a local data model and receives a local update.

## Low-level MQTT operations

The core client package also wraps `ILowLevelMqttClient`: `Connect`, `Disconnect`, `Send`, `Receive`, `InspectPacket`, and property snapshots have observable and `Observe...` asynchronous forms. Factory overloads accept MQTTnet loggers and adapter factories; server factories also accept server adapters and retained-message initialization. These hooks allow custom transports and diagnostics to participate in the same reactive lifetime management.

## MQTT extension packages

The RPC and TopicTemplate packages extend the corresponding official MQTTnet 5.2 packages. Both have lean and System.Reactive variants and integrate with the existing client and message streams.

WebSocket connections use the built-in MQTTnet transport configured by [`WithWebSocketUri`](#websocket) or `WithWebSocketServer`. The legacy WebSocket4Net extension is intentionally excluded.

### RPC requests

`MQTTnet.Rx.Extensions.Rpc` creates an RPC client over an existing MQTT client with `CreateRpcClient`, including a builder callback for custom RPC topic generation. `Execute` and `ExecuteString` return cold observable requests with a timeout; disposing the subscription cancels the pending request. `ObserveExecute` and `ObserveExecuteString` expose asynchronous observable requests with subscription cancellation. Payload overloads support binary or UTF-8 data, QoS selection, and topic-generation parameters. Keep the RPC client alive while requests are running and dispose it when the connection session ends.

`ExecuteRpc` sends one request from a client sequence. A request without an answer ends the sequence with an `MqttCommunicationTimedOutException` at the timeout, even when the broker no longer answers:

```csharp
using System.Text;
using MQTTnet.Exceptions;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Extensions.Rpc;
using ReactiveUI.Primitives;

using var request = Create.MqttClient()
    .WithClientOptions(static options => options.WithTcpServer("localhost", 1883))
    .ExecuteRpc(TimeSpan.FromSeconds(5), "device.temperature", [])
    .Subscribe(
        static response => Console.WriteLine(Encoding.UTF8.GetString(response)),
        static failure => Console.WriteLine(failure is MqttCommunicationTimedOutException ? "No answer." : failure.Message));
Console.ReadLine();
```

`HandleRpc` answers the requests of one method while it is subscribed. Requests are handled one after the other, and each one emits an `MqttRpcHandledRequest`. Its `Failure` is set when the handler fails or when the broker refuses the response, and the sequence continues. An observer that throws ends the sequence. `ObserveHandleRpc` is the asynchronous form and continues also in this case.

```csharp
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Extensions.Rpc;
using ReactiveUI.Primitives;

using var responder = Create.MqttClient()
    .WithClientOptions(static options => options.WithTcpServer("localhost", 1883))
    .SelectMany(static client => client.HandleRpc(
        "device.temperature",
        static (request, cancellationToken) => ValueTask.FromResult("21.5"u8.ToArray())))
    .Subscribe(
        static handled => Console.WriteLine($"{handled.Request.MethodName}: {handled.Failure?.Message ?? "answered"}"),
        static failure => Console.WriteLine(failure.Message));
Console.ReadLine();
```

The [`Request`](#request-and-response) method of the client package offers request and response without this package. It uses the MQTT 5 response topic instead of the RPC topic convention.

### Topic templates

`MQTTnet.Rx.Extensions.TopicTemplate` uses an `MqttTopicTemplate` to supply parameter values:

| Method | Purpose |
| --- | --- |
| `TopicTemplateMessages` | Subscribes at the broker, emits each message together with its template parameters, and unsubscribes when it is disposed |
| `SelectTopicTemplateMessages` | Does the same for an existing message stream without subscribing |
| `WhereTopicTemplate`, `SelectTopicTemplateParameters` | Filter a message stream, or emit only the parameters |
| `SubscribeTopicTemplate`, `SubscribeTopicTemplates` | Subscribe to one template, or to several in one request |
| `UnsubscribeTopicTemplate` | Removes a subscription |
| `PublishTopicTemplate` | Publishes a message; the builder callback configures the payload and the MQTT 5 metadata |
| `BuildResponseMessage` | Copies the response topic and the correlation data of a request into a response builder, and rejects requests without a response topic |

The subscribe, unsubscribe, and publish operations are cold and have an `Observe...` asynchronous form.

Every subscription of `TopicTemplateMessages` owns the broker subscription of its filter and removes it at the end. When several observers of one client need the same template, share one `TopicTemplateMessages` sequence between them, for example with `.Publish().RefCount()`.

```csharp
using System.Text;
using MQTTnet.Extensions.TopicTemplate;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.Extensions.TopicTemplate;
using ReactiveUI.Primitives;

var template = new MqttTopicTemplate("factory/{machine}/state");

// Subscribes at the broker, keeps the parameters with each message and unsubscribes when it is disposed.
using var states = Create.MqttClient()
    .WithClientOptions(static options => options.WithTcpServer("localhost", 1883))
    .TopicTemplateMessages(template, MqttQualityOfServiceLevel.AtLeastOnce)
    .Subscribe(static value => Console.WriteLine(
        $"{value.Parameters["machine"]}: {Encoding.UTF8.GetString(value.Message.Payload)}"));

using var publication = Create.MqttClient()
    .WithClientOptions(static options => options.WithTcpServer("localhost", 1883))
    .PublishTopicTemplate(
        template.WithParameter("machine", "press-1"),
        static message => message.WithPayload("running").WithRetainFlag())
    .Subscribe(static result => Console.WriteLine(result.ReasonCode));
Console.ReadLine();
```

## MQTTnet.Rx Toolkit

`src/MQTTnet.Rx.Toolkit` is a desktop application for watching and testing MQTT brokers. It uses Avalonia, CrissCross.Avalonia.UI, and ReactiveUI.SourceGenerators and targets .NET 11. Its reactive code uses the lean `MQTTnet.Rx.Client` and `MQTTnet.Rx.Server` projects with ReactiveUI.Primitives throughout. Windows builds also include the lean TwinCAT bridge; the official Beckhoff ADS SDK requires System.Reactive internally. The portable MQTT-only build has no System.Reactive dependency. The application is not a NuGet package, so build it from the repository.

### Build and start

Build the solution, then launch the toolkit:

```bash
dotnet run --project src/MQTTnet.Rx.Toolkit -c Release --no-build
```

The build for Linux and macOS can be published as a native application:

```bash
dotnet publish src/MQTTnet.Rx.Toolkit -c Release -r linux-x64
```

The output contains the executable and two native libraries, `libSkiaSharp` and `libHarfBuzzSharp`, which must stay next to it. The publish shows trim and AOT warnings from Avalonia.Controls.DataGrid and CrissCross.Avalonia.UI. The Windows build includes the TwinCAT bridge, which loads types by reflection, so it is published as a normal self-contained application.

### What each tab is for

| Task | Tabs |
| --- | --- |
| Watch traffic | **Topics**, **Messages**, **Statistics**, **Packets**, **Exchanges** |
| Send and control | **Publish**, **Dashboard** |
| Find faults | **Issues**, **Exchanges**, **Session**, **Diagnostics**, **Log** |
| Discover | **Brokers**, **Devices**, **Retained** |
| Run and watch a broker | **Embedded broker**, **Broker metrics** |
| Publish PLC data (Windows) | **TwinCAT** |

Every table can be sorted by its column headers.

### Connections

The default settings start a local MQTTnet.Rx.Server on loopback port 1883 and connect to it. Configure TCP, MQTT URI, or native WebSocket connectivity in the connection panel; advanced sections expose MQTT session settings, transport options, TLS and client certificates, and last-will metadata.

- **Start broker** and **Stop broker** run the [embedded broker](#embedded-broker) without connecting the Toolkit client. The label next to the buttons shows whether it is running. If you change **Embedded Server Port** and connect again, the broker restarts on the new port.
- **Reconnect automatically** restores a lost connection. The first attempt starts after about one second, and the delay grows to about 30 seconds. The Toolkit stops trying when the broker refuses the login permanently, when another client takes over the session, or when you choose **Disconnect**.
- **Subscribe to the topic filter after connecting** controls the automatic subscription. If the broker refuses a filter, the client stays connected, the status shows how many subscriptions failed, and **Log** gives the broker's reason.
- **Active subscriptions** lists every requested filter with its state and the number of received messages. **Remove** unsubscribes from a filter. After a reconnect, the Toolkit subscribes again unless the broker kept the session.
- MQTT 3.1, 3.1.1 and 5.0 work with the default settings. **Log** names the entered options that have no effect with the selected version or transport.
- **Allow untrusted certificates** accepts a private or self-signed certificate. A certificate for another host name and a revoked certificate are still refused. For a private authority, enter its PEM or DER files as the trust chain, separated by semicolons. A PEM file can contain several certificates.
- Pinned thumbprints can be SHA-1 or SHA-256, with or without colons and spaces.

Certificate settings support files, operating-system stores, client certificate selection and pinned server certificates. Native WebSocket settings include credentials, cookies, headers, proxy and compression options. Binary credentials, authentication data, will payloads and correlation data can be entered as hexadecimal or Base64. Ordered authentication response steps consume one response for each matching broker challenge; the live exchange action sends the configured MQTT reason code on the current connection. Custom stream providers and application-specific callbacks are composition hooks in `ConnectionOptionsViewModel`.

The **Profiles** panel saves all connection and subscription settings under a name. The profiles are stored in `connection-profiles.json` in the `MQTTnet.Rx.Toolkit` folder of your application data. A file that cannot be read is renamed, not overwritten.

- **Load** replaces the current settings. Connect afterwards to use them.
- **Export** and **Import** exchange a profile as a JSON file.
- Passwords, tokens and authentication data are left out. The panel names what is missing after an export, an import or a load.
- **Include passwords and tokens** writes them as readable text. Everybody who gets the file can use them.

### Embedded broker

The **Embedded broker** tab starts an MQTT broker on this computer. The Toolkit client does not have to connect to it.

| Setting | Meaning |
| --- | --- |
| Port | The unencrypted port. It is the same value as **Embedded Server Port** in the connection panel. |
| Accept connections from other computers | Listens on all network interfaces. The default is this computer only. The tab shows a warning while this is selected. |
| Required user name and password | Clients with other credentials are refused. Every client can connect while both fields are empty. |
| Encryption (TLS) | Adds an encrypted port with a certificate file (`.pfx` or `.p12`) that contains the private key. Unencrypted connections can be refused. |
| Keep sessions | Keeps the subscriptions and waiting messages of offline clients. |
| Waiting messages per client | The queue limit, and which message is dropped when the queue is full. |
| File for retained messages | Keeps retained messages in a JSON file. They are kept in memory only when the field is empty. |
| Limits announced to MQTT 5 clients | Receive maximum, packet size, topic alias maximum, keep alive, quality of service and retained messages. The broker announces these limits but does not enforce them. |
| System topics ($SYS) | Publishes the usual metrics below `$SYS/broker` with the topic names of Mosquitto. |

**Apply changed settings** restarts the broker when a setting has changed. This disconnects all clients.

- **Clients**, **Sessions**, **Subscriptions** and **Retained** show the current state and can be filtered. You can disconnect a client, delete a session, and delete one or all retained messages.
- **Problems** lists denied connections, client IDs that are used twice, dropped messages and messages without a subscriber. Equal problems share one row with a count.
- Failed TLS handshakes and broken connections have no client ID. **Log** shows them with the source *MQTTnet broker*.

The **Broker metrics** tab subscribes to `$SYS/#` on the connected broker. It shows known topics of Mosquitto, EMQX, HiveMQ and similar brokers with a readable name, a formatted value and the change since the previous value. Unknown topics are listed as well. Some brokers send their values only every 10 to 60 seconds, publish no system topics, or hide them from normal users.

### Topics and publishing

MQTT does not expose a standard complete topic catalog. A remote broker only delivers traffic permitted by the connection's subscriptions and broker ACLs. The topic tree therefore represents observed topics; subscribe to `#` for ordinary topics and `$SYS/#` separately for broker status, when allowed. The embedded broker can additionally expose traffic through its server event stream.

The message builder validates JSON, text, number, boolean, hex and Base64 payloads and supports MQTT 5 properties.

The topic tree stops at 20,000 topic levels, and very fast traffic can drop entries from the display. **Log** reports both. The filter above the tree only hides topics. It never discards messages.

### Record, replay and measure messages

**Messages** records every message that the Toolkit client receives and, while the embedded broker runs, every message that the broker sees. The **Seen by** column shows which of them saw it. With both running, one publish appears twice.

- The history keeps the newest 10,000 messages. You can keep up to 100,000. It uses at most 64 MB, so large payloads can remove older messages earlier. The status line shows how many messages were removed.
- Filter by topic (`plant/+/state`, `plant/#` or a part of the name), payload text, publisher, QoS, retain flag and origin. A filter only hides messages.
- **Pause** stops the list, not the recording.
- Select a message to see it as text, JSON, hex or Base64, or to see its MQTT properties.
- **Export capture** writes the listed messages as JSON Lines, one message per line. Payloads that are not valid text are stored as Base64.
- **Export CSV** writes a table for spreadsheets. Cells that a spreadsheet would run as a formula start with an apostrophe.
- **Open capture** reads a JSON Lines capture of up to 512 MB. Live messages are still recorded.
- **Replay listed messages** publishes the messages to the connected broker at 0.1x to 100x speed, at the original speed or without pauses. Use a topic prefix such as `test/` to keep a replay away from real devices. Clear **Keep retain flags** to leave the retained values of the broker unchanged.

> [!WARNING]
> User properties with names such as `password`, `token` or `authorization` are shown and exported as `***`, and a replay sends this text. Payloads are exported unchanged. Check them for secrets before you share a file.

**Statistics** shows the messages and the payload bytes per second of the last five minutes. Its table lists count, rate, usual interval, last value, last message and payload sizes for up to 20,000 topics.

- A topic is marked as silent after three usual intervals without a message, but not before 5 seconds. Set a limit in seconds to use the same limit for all topics.
- Choose whether the numbers describe the Toolkit client or the embedded broker. They are never added, because both see the same message. Sizes count the payload only.

### Find faults

**Issues** checks the content of all messages. Each problem appears once per topic, with the number of messages and the newest detail. You can switch off the naming conventions and change the size limit of 128 KB.

| Level | Examples |
| --- | --- |
| Error | Invalid UTF-8 text, invalid JSON where JSON is expected |
| Warning | Retained command, topics that differ only in letter case, unexpectedly large payload |
| Hint | Leading slash and other naming conventions |

**Packets** lists the decoded MQTT control packets of the Toolkit client and of the embedded broker. Filter by text, packet group, source or failures, pause the table, and select a packet to see its fields, payload and bytes. The table keeps the newest 5,000 packets and shows how many older ones were removed.

**Exchanges** pairs each request with its answer: PUBLISH with PUBACK or PUBREC, PUBREL and PUBCOMP, SUBSCRIBE with SUBACK, UNSUBSCRIBE with UNSUBACK, CONNECT with CONNACK, and PINGREQ with PINGRESP. It lists exchanges that are open, slow, duplicate, refused or incomplete, and explains the selected one in words. **Slow after** sets the limit in milliseconds.

**Session** compares the values that the client requested with the values that the broker granted, and marks the differences. **Log** gets a warning when a message or a subscription exceeds an announced limit. The Toolkit sends it anyway.

The lower part of **Session** measures latency. **Ping** repeats PINGREQ. **Round trip** publishes to a private topic below `mqttnet-rx/latency/` and waits for the message to come back, so the client needs permission to publish and subscribe there. Other subscribers of that topic see these messages. An answer counts as lost after 5 seconds.

**Diagnostics** tests the configured connection step by step: DNS, TCP, TLS, WebSocket, CONNECT, SUBSCRIBE and a PUBLISH round trip. Each step shows its result, its time and a hint when something is wrong.

- The test uses a separate connection with a random client ID, so an open connection stays as it is.
- One message is published to the test topic. Leave the topic empty to test only CONNECT.
- **Use the configured client ID** checks access rules that depend on the client ID. The broker then disconnects a client that already uses it.

**Log** can be filtered by level and text. **Record MQTTnet messages** selects which internal messages of the MQTTnet client and of the embedded broker are recorded. *Everything, with each packet* is useful for short investigations and fills the log quickly under load.

Packets, exchanges, latency samples and the log can be exported as CSV. Packet views, exports and the log mask user names, passwords and authentication data. Exported packets contain message payloads, so check them before you share a file.

### Discover brokers, devices and retained messages

Nothing is sent before you start a search. Scan only networks that you are allowed to test.

The **Brokers** tab finds brokers in two ways:

- **Find announced brokers** asks the local networks with multicast DNS.
- **Scan hosts** and **Scan subnet** check the listed ports. Add `/tls`, `/ws` or `/wss` to a port to select the transport, for example `8883/tls`. Subnets must be private, link-local or loopback IPv4 ranges of /24 or smaller. A scan is rate limited, sends no credentials and disconnects at once.

**Use selected broker** copies the address into the connection settings and removes the old passwords and tokens.

The **Devices** tab lists devices that describe themselves with Home Assistant discovery, Sparkplug B, Tasmota or Homie. It reads the messages of the Toolkit client and of the embedded broker. **Scan retained messages** also reads the descriptions that the broker has stored. Select a device to see its values, and select a value to use its topic in the editors or on the dashboard. The note of a Sparkplug edge node shows how many messages were lost according to the sequence numbers.

The **Retained** tab lists the retained messages for a topic filter. Both scans use a second connection to the configured broker and only read.

The limits are 2,000 devices, 1,000 values for each device, 50,000 messages for each scan and 5,000 rows in the retained table. The tabs say when something is not shown.

### Dashboard

Select a topic or message, choose **Use**, then publish a new value or add the topic to the dashboard. Dashboard tiles can display text, JSON, binary values, boolean status or a gauge. Tile settings include units, gauge bounds, QoS, retained publishing, automatic visual selection and preserving editor changes while messages arrive. Reorder or remove tiles and choose **Save layout** to persist the dashboard under the current user's local application data directory.

### TwinCAT structure setup

Windows Toolkit builds include the lean `MQTTnet.Rx.TwinCAT` bridge. Connect to the desired MQTT broker, open **TwinCAT**, enter the AMS Net ID, ADS runtime port, structure symbol and topic prefix, then choose **Subscribe structure**. The bridge publishes current member values and subsequent changes. Retained publishing makes the values available to later MQTT subscribers; an optional republish interval refreshes unchanged values. **Stop structure**, disconnecting MQTT, or closing the Toolkit releases the bridge. Connection progress and ADS failures appear in **Log**.

For example, subscribing to `GVL.Rig` under `plc/rig` produces member topics such as `plc/rig/Pressure`. The values appear in **Topics** and can be added to the dashboard. ADS routes must already exist on the machine. Use the actual runtime port and symbol spelling from the PLC: TwinCAT 2 commonly uses port 801 and `.Rig`, while TwinCAT 3 commonly uses port 851 and `GVL.Rig`.

Nested structures are traversed recursively: `Rig.Sensor.Pressure` produces a `Sensor/Pressure` member path. TwinCAT 2 tables normalize member paths to uppercase for both initial values and changes; TwinCAT 3 tables preserve member casing. Arrays are published as JSON arrays at their member topic. Initial replay duplicates are removed, while an explicit republish interval refreshes every member even when its value has not changed.

**Export settings** produces a JSON `TwinCatStructureOptions` configuration for another application; **Apply settings** loads it back into the editor. Runtime delegates are excluded from this configuration. Non-Windows builds retain the portable MQTT workspace without ADS. To explicitly build the portable version on Windows, pass `-p:EnableTwinCat=false`.

A hosted bridge can use the same configuration without per-member publication subscriptions:

```csharp
using IoT.Driver.TwinCATRx;
using MQTTnet.Rx.Client;
using MQTTnet.Rx.TwinCAT;

var clients = MQTTnet.Rx.Client.Create.ResilientMqttClient()
    .WithResilientClientOptions(options => options
        .WithAutoReconnectDelay(TimeSpan.FromSeconds(5))
        .WithClientOptions(client => client.WithTcpServer("localhost", 1883)));

var settings = new TwinCatStructureOptions
{
    AmsNetId = "192.168.1.10.1.1",
    AdsPort = 851,
    PlcVariable = "GVL.Rig",
    TopicPrefix = "plc/rig",
    Retain = true,
    RepublishInterval = TimeSpan.FromSeconds(1),
    ErrorHandler = error => Console.Error.WriteLine(error.Message),
};

using var bridge = clients.PublishTcStructure(settings, static () => new RxTcAdsClient());
// Keep this lease alive for the host lifetime; dispose it when the host stops.
```

Already linked `HashTableRx` structures can be passed to `PublishTcStructure(structure, settings)`, which returns a publication observable. `ObserveTcStructureMessages` exposes the generated topic/payload stream for further composition. `MemberFilter`, `TopicFactory` and `PayloadFormatter` customize the published subset and wire protocol. Keep application-specific command allowlists and member writes in the host; automatic structure telemetry does not write incoming MQTT data to the PLC or write a whole stale structure back.

For an existing protocol that sends named JSON values to a shared status topic, use `TopicFactory` to select that topic and `PayloadFormatter` to serialize the member name and value. Deduplication tracks each member separately even when several members share a topic. `IsTcStructureMember` matches a member name case-insensitively, including dotted path suffixes, for custom filters and command routing.

### Extending the Toolkit

The Toolkit's types are internal. A new monitoring feature uses three parts:

1. `IToolkitSession` connects the client, runs the embedded broker and publishes what they observe: `Connection`, `Messages`, `ClientPackets`, `BrokerPackets`, `BrokerChanges` and `Log`. The sequences run on background threads and end when the session is disposed.
2. `ToolkitContext` gives view models the session, the clock, the log, the operation runner and the UI event queue. Use `Ui.EnqueueOrDrop` for frequent events and `Ui.Post` for state changes.
3. Each tab and each section of the connection panel is a `UserControl` in `Views`. Add a view with `x:DataType` and a `TabItem` in `MainWindow.axaml`. Sortable table columns need a `CustomSortComparer`, for example from `RowComparers`, because sorting by property name does not work in a native build. `RecentRows` keeps the newest rows of a table, and `LiveTable` updates rows in place without losing the selection.

The session also works without a window:

```csharp
const int port = 2883;
await using var session = new MqttToolkitSessionService();
using var packets = session.BrokerPackets.SubscribePrimitives(
    static packet => System.Diagnostics.Debug.WriteLine($"{packet.ClientId} {packet.Direction}: {packet.Packet}"));

var options = new EmbeddedBrokerOptions(
    port,
    BrokerBindScope.AllInterfaces,
    static server => server.WithMaxPendingMessagesPerClient(500));
await session.StartEmbeddedServerAsync(options, cancellationToken);

using var connection = new ConnectionOptionsViewModel { Port = port };
await session.ConnectAsync(connection.BuildConnectRequest(), cancellationToken);
_ = await session.SubscribeAsync(new("plant/#", MqttQualityOfServiceLevel.AtLeastOnce), cancellationToken);
```

`BrokerBindScope.AllInterfaces` lets other computers connect. Use `BrokerBindScope.Loopback` for local tests.

A view model that lists the broker's packets:

```csharp
internal sealed class BrokerPacketsViewModel : ViewModelBase, IDisposable
{
    private readonly IDisposable _subscription;

    internal BrokerPacketsViewModel(ToolkitContext context) =>
        _subscription = context.Session.BrokerPackets.SubscribePrimitives(
            packet => context.Ui.EnqueueOrDrop(() => Rows.Insert(0, packet)));

    public ObservableCollection<BrokerPacket> Rows { get; } = [];

    public void Dispose() => _subscription.Dispose();
}
```

`FakeToolkitSession` in the test project replaces the network. It records calls and lets a test publish any event:

```csharp
await using var session = new FakeToolkitSession();
await using var context = new ToolkitContext(session, TimeProvider.System, static action => action());
using var viewModel = new BrokerPacketsViewModel(context);

session.Outputs.BrokerPackets.OnNext(
    new(TimeProvider.System.GetLocalNow(), MqttPacketFlowDirection.Inbound, "sensor-1", new MqttPingReqPacket()));

await Assert.That(viewModel.Rows[0].ClientId).IsEqualTo("sensor-1");
```

## Upgrade notes

These changes since version 5.2.0 can be noticed by an existing application.

### All packages

- The packages target .NET 10 and .NET 11. .NET 8 and .NET 9 are no longer supported.
- The packages use ReactiveUI.Primitives 11 and IoT-Driver 2.1.

### Client package

- `WithClientOptions` reports a failed connection through `OnError`. Before, the synchronous form reported nothing.
- A broker that refuses a connection causes an `MqttClientConnectRejectedException`. Before, the sequence continued with a client that was not connected.
- `MqttClientOptions.Timeout` applies to every connection attempt that the library starts.
- `SubscribeToTopic` retries with a delay that grows from about 200 ms to 10 seconds. Before, it retried without a pause.
- A refused subscription is an error and is retried, or ends the sequence with `retryOnError: false`.
- An empty topic throws an `ArgumentException` when `SubscribeToTopic` or `SubscribeToTopics` is called.
- Topic subscriptions are restored after a connection that starts a new session.
- `WithAutoReconnect` counts a refused connection as a failed attempt.
- `PublishMany` and `PublishMessage` keep messages that arrive before the first client, and send messages in flight again after a lost connection. A reconnected client does not publish the last message again.
- `PublishMessage` with topic and payload pairs reports a message that failed three times and continues with the next one.
- A factory client sends DISCONNECT before it is disposed, so a normal end no longer triggers the Last Will. This is also true for resilient clients.
- A responder no longer delays `ConnectAsync`, and a lost connection no longer ends it.
- A responder, a request, and `GetRetainedMessages` fail when the broker does not answer their SUBSCRIBE in time. Before, they waited forever.
- `ServerCapabilities` reports the current connection of a client that this library connected.
- Clients send their keep-alive pings as often as an MQTT 5 broker demands. `MqttClientOptions.KeepAlivePeriod` holds that value while the client is connected.
- `PingPeriodically` and `ConnectionStatus` use a client that is emitted several times only once.
- `Disconnected` and packet events that overlap are delivered one after the other. Before, asynchronous observers missed some of them.
- A bridge from an asynchronous to a synchronous sequence ignores values after an error.
- The TLS helpers of the options builder add to each other. Before, a later helper replaced the earlier settings.
- `ToObject` gives the default value for an empty payload.
- `Observe` subscribes to its source with the first observer and releases it with the last one.
- The asynchronous `WithBackPressureDrop` and `WithBackPressureQueue` drop messages at their limit.
- Topic groups continue after the subscription to `GroupByTopic` or `GroupByTopicLevel` ended.
- The first `InspectPacket()` subscription on a connected client starts with its next connection.
- The `WithLastWillJson` overloads without type information cause trim and AOT warnings.

### Resilient client

- A message that the broker refused has an exception in `ApplicationMessageProcessed`. Before, it was reported as a success.
- Messages that cannot be delivered are dropped and reported by `ApplicationMessageSkipped`.
- The client waits one second before it repeats a failed message.
- A QoS 0 message that was lost with the connection is dropped and reported.
- The time in the queue counts for the message expiry interval, and expired messages are skipped.
- `EnqueueAsync` throws when the storage cannot save the message, and the message is not queued.
- A queue restored from the storage is trimmed to `MaxPendingMessages`.
- Exceptions of your event handlers are logged and no longer stop the client.
- `ConnectionStateChanged` is raised for every change, also when `StopAsync` closes the connection.
- `WhenReady` subscribes to a source that failed again, with a growing delay. It also emits a client that connects while the pipeline is being attached.
- Pipelines that share a client wait for a start that is already running. Before, the second one failed.
- The options builder throws an `ArgumentOutOfRangeException` for negative delays and intervals.
- `EnqueuedAt` is set whenever a message is queued. A value that you set is replaced.
- The packet size limit of the broker is compared with the whole packet, including headers and properties.
- After a lost connection, the client waits for message handlers that still run, up to the client timeout, before it connects again.
- Disposing the subscription of `Start`, `Stop`, `Subscribe`, `Unsubscribe`, or `Ping` cancels the operation.

### Server, ASP.NET Core, and extension packages

- `MqttServerWithRetainedMessages` and its asynchronous form write `RetainedMessages.json` and restore it on the next start.
- A retained-message file that is not valid is renamed, and the server starts without messages.
- The asynchronous server factories retry a failed start.
- An observer of `ObserveIsStartedChanges` that is slow or fails no longer holds up the server.
- `SubscriptionsChanges` combines changes that arrive while its observer is busy.
- `HandleRpc` reports a response that the broker refused as a failure of the request.
- `MapMqttWebSocket` aborts open connections when the application stops.
- An RPC timeout ends the sequence with an `MqttCommunicationTimedOutException` instead of a `TaskCanceledException`.
- Asynchronous RPC and topic-template operations report a failure as a failed completion, not as an exception of `SubscribeAsync`.

### Industrial packages

- A failed payload or device write no longer ends a bridge or throws into the MQTT client. It goes to `onError`, or to `System.Diagnostics.Trace`.
- A write bridge no longer writes a message that arrived before the bridge was started. Before, it wrote the last value of the topic when another pipeline of the same client already used the topic.
- `SubscribeOmronPlcTagOrdered` continues after a failure.
- `SubscribeABPlcTag` writes asynchronously and in order, also when `AutoWriteValue` is `false`, and reports rejected writes.
- S7 writes that the driver would ignore without a message, such as a write to an unknown tag, are reported.
- A value that a payload formatter rejects is traced and skipped. Before, some bridges subscribed to the device again.
- `PublishABPlcTag`, `PublishS7PlcTag`, and the Omron bridge use the invariant culture instead of the current culture.
- JSON payloads contain NaN and infinite numbers as strings.
- `PublishS7PlcTags` publishes every change. Before, every second change was missing.
- Modbus publishers no longer publish `null` while the device is disconnected, and never overlap two reads.
- A message for a Modbus bridge that arrives without a connected master is reported and not written later.
- Modbus sequences of `FromFactory` and `FromSerialFactory` stay open until the subscription ends.
- `Serialize` and `DeSerialize` of the Modbus package without type information cause trim and AOT warnings.
- The Mitsubishi bulk formatter no longer publishes failed reads as empty payloads.
- TwinCAT logical-tag writes run one after the other and fail after 10 seconds without confirmation.
- `PublishTcStructure` reports failures to `ErrorHandler` or `Trace`, and no longer to `OnError`.
- `SubscribeTcStructWrite` causes a trim warning.

### Toolkit

- **Errors** is now **Issues**. It shows one row per problem and topic with a count.
- The filter on the **Topics** tab hides messages. Before, it discarded them on arrival.
- The topic tree counts a message once when both the client and the embedded broker see it.
- The log no longer has an entry for each packet, and the option **Trace client packets** is gone. The **Packets** tab lists the packets.
- **Log** records warnings and errors of MQTTnet, names the values that the broker changes or limits, and warns before a request exceeds an announced limit.
- The embedded broker removes expired sessions and expired retained messages, and assigns a client ID to clients that connect without one.
- **Start broker** and **Connect** use the settings of the **Embedded broker** tab. The defaults are the same as before.

## Building the repository

The repository builds with the release .NET 11 SDK. `global.json` pins SDK `11.0.101` and accepts later `11.0.1xx` patches, but never preview SDKs. The test matrix also needs the .NET 10 runtime. On Windows, use a Visual Studio version that supports the .NET 11 targets.

Every build script is a C# file-based app, so the SDK is the only prerequisite on any operating system. Build with the configured analyzers and warnings treated as errors:

```bash
dotnet run build.cs -- Compile --configuration Release
```

`build.cmd` and `build.sh` forward to the same script. On Linux and macOS, `./build.sh` also bootstraps a repository-local SDK when the pinned one is not installed. The solution compiles on Linux and macOS as well as Windows; the TwinCAT assemblies compile everywhere but only run on Windows.

Then run the complete TUnit framework matrix and the strict coverage gate:

```bash
dotnet run src/eng/test-coverage.cs -- --results-directory ./artifacts/coverage-current
```

Use a fresh results directory for each run. The runner evaluates each test project's target frameworks, invokes its compiled test assembly with Microsoft Testing Platform coverage, and checks every production assembly, including the Toolkit, for 100% line and branch coverage. It fails on missing assemblies and individual uncovered entries, even if aggregate percentages round up to 100%, and lists each uncovered source line. Windows-only frameworks are skipped on other operating systems, and the gate reports the TwinCAT assemblies as not verified there. Test assertions use TUnit.

If the SDK-local runtime host cannot locate the required .NET 10 and 11 runtimes, pass the host where those runtimes are installed:

```bash
dotnet run src/eng/test-coverage.cs -- --dotnet-host "C:\Program Files\dotnet\dotnet.exe" --results-directory ./artifacts/coverage-current
```

| Script | Purpose |
| --- | --- |
| `build.cs` | Runs the NUKE pipeline |
| `src/eng/test-coverage.cs` | Runs all test modules with coverage, then the coverage gate |
| `src/eng/verify-coverage.cs` | Runs only the coverage gate over existing reports |
| `src/eng/export-coverage.cs` | Converts one binary coverage report to Cobertura |
| `src/eng/verify-package-layout.cs` | Checks the identities of the packed NuGet family |
| `src/eng/verify-package-signatures.cs` | Checks the signature of every DLL inside the signed NuGet packages |
| `src/eng/aot-smoke.cs` | Exercises the core packages as a native program |
| `src/eng/export-public-api.cs` | Generates the public API reference of this README |

The release workflow signs the packages and the DLL files inside them with SafeSign. [Package signing](https://github.com/ChrisPulman/MQTTnet.Rx/blob/main/.github/workflows/README.md) describes the job, its secrets and its test.

## Contributing

Issues and pull requests are welcome. Keep public API additions documented in this README and include tests for behavior changes.

## License

MQTTnet.Rx is licensed under the [MIT License](LICENSE).

---

**MQTTnet.Rx** - Empowering Industrial Automation with Reactive Technology ⚡🏭
