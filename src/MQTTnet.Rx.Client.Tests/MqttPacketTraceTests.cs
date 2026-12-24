// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Diagnostics.PacketInspection;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Packets;
using MQTTnet.Protocol;
using MQTTnet.Rx.Client.Tests.Helpers;
using ReactiveUI.Primitives.Async;
#if REACTIVE_SHIM
using Signal = ReactiveUI.Primitives.Reactive.Signals.Signal;
#else
using Signal = ReactiveUI.Primitives.Signals.Signal;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies typed decoding of inspected MQTT packets.</summary>
public sealed class MqttPacketTraceTests
{
    /// <summary>The user name that descriptions must hide.</summary>
    private const string UserName = "operator-name";

    /// <summary>The password that descriptions must hide.</summary>
    private const string Password = "secret-password";

    /// <summary>The authentication data that descriptions must hide.</summary>
    private const string Token = "secret-token";

    /// <summary>The authentication method of the sample packets.</summary>
    private const string AuthenticationMethod = "TOKEN";

    /// <summary>The topic of traced messages.</summary>
    private const string Topic = "trace/value";

    /// <summary>The packet identifier of traced messages.</summary>
    private const ushort PacketIdentifier = 7;

    /// <summary>The encoder buffer size.</summary>
    private const int BufferSize = 256;

    /// <summary>The number of packets raised by each direction in the concurrency test.</summary>
    private const int ConcurrentPackets = 200;

    /// <summary>The longest wait for broker traffic.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Gets the encoded authentication data.</summary>
    private static ReadOnlySpan<byte> TokenBytes => "secret-token"u8;

    /// <summary>Verifies the envelope of a decoded packet.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ToPacketTraceDecodesPublishAsync()
    {
        var packet = new MqttPublishPacket { Topic = Topic, PacketIdentifier = PacketIdentifier, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce };
        var args = Inspect(packet, MqttProtocolVersion.V500);
        var trace = args.ToPacketTrace(new MqttPacketTraceOptions { TimeProvider = new FixedTimeProvider(DateTimeOffset.UnixEpoch) });

        await Assert.That(trace.Timestamp).IsEqualTo(DateTimeOffset.UnixEpoch);
        await Assert.That(trace.Direction).IsEqualTo(MqttPacketFlowDirection.Outbound);
        await Assert.That(trace.PacketType).IsEqualTo(MqttControlPacketType.Publish);
        await Assert.That(trace.Name).IsEqualTo("PUBLISH");
        await Assert.That(trace.PacketIdentifier).IsEqualTo(PacketIdentifier);
        await Assert.That(trace.Length).IsEqualTo(args.Buffer.Length);
        await Assert.That(trace.Raw.ToArray()).IsEquivalentTo(args.Buffer);
        await Assert.That(trace.DecodeError).IsNull();
        await Assert.That(((MqttPublishPacket)trace.Packet!).Topic).IsEqualTo(Topic);
        await Assert.That(trace.ToString()).StartsWith("Outbound Publish: [Topic=trace/value]");
    }

    /// <summary>Verifies packets without an identifier.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task ToPacketTraceOmitsMissingIdentifierAsync()
    {
        var publish = Inspect(new MqttPublishPacket { Topic = Topic }, MqttProtocolVersion.V500).ToPacketTrace();
        var ping = Inspect(MqttPingReqPacket.Instance, MqttProtocolVersion.V500).ToPacketTrace();

        await Assert.That(publish.PacketIdentifier).IsNull();
        await Assert.That(ping.PacketIdentifier).IsNull();
        await Assert.That(ping.Name).IsEqualTo("PINGREQ");
    }

    /// <summary>Verifies damaged packets become part of the trace.</summary>
    /// <param name="hexPacket">The packet bytes.</param>
    /// <param name="name">The expected packet name.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments("", "RESERVED")]
    [Arguments("30", "PUBLISH")]
    [Arguments("3005", "PUBLISH")]
    [Arguments("30FFFFFFFF7F", "PUBLISH")]
    [Arguments("100101", "CONNECT")]
    [Arguments("0000", "RESERVED")]
    public async Task ToPacketTraceCapturesDecodeErrorAsync(string hexPacket, string name)
    {
        var buffer = Convert.FromHexString(hexPacket);
        var trace = new InspectMqttPacketEventArgs(MqttPacketFlowDirection.Inbound, buffer).ToPacketTrace();

        await Assert.That(trace.Packet).IsNull();
        await Assert.That(trace.DecodeError).IsAssignableTo<MqttProtocolViolationException>();
        await Assert.That(trace.Name).IsEqualTo(name);
        await Assert.That(trace.Length).IsEqualTo(buffer.Length);
        await Assert.That(trace.Describe()).Contains(trace.DecodeError!.Message);
    }

    /// <summary>Verifies a trace without a packet and without a reason can be described.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DescribeSupportsMissingPacketAsync()
    {
        var trace = new InspectMqttPacketEventArgs(MqttPacketFlowDirection.Inbound, []).ToPacketTrace() with { DecodeError = null };

        await Assert.That(trace.Describe()).IsEqualTo("RESERVED: [Length=0] [DecodeError=]");
    }

    /// <summary>Verifies text descriptions hide credentials unless the caller asks for them.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DescribeMasksCredentialsByDefaultAsync()
    {
        foreach (var packet in CreateCredentialPackets())
        {
            var trace = Inspect(packet, MqttProtocolVersion.V500).ToPacketTrace();

            await Assert.That(trace.DecodeError).IsNull();
            foreach (var text in new[] { trace.Describe(), trace.Describe(false), trace.ToString() })
            {
                await Assert.That(text).DoesNotContain(UserName);
                await Assert.That(text).DoesNotContain(Password);
                await Assert.That(text).DoesNotContain(Token);
                await Assert.That(text).Contains("***");
            }

            await Assert.That(trace.Describe(true)).Contains(Token);
        }
    }

    /// <summary>Verifies the CONNECT description can print user name and password on request.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DescribeIncludesCredentialsOnRequestAsync()
    {
        var text = Inspect(CreateCredentialPackets()[0], MqttProtocolVersion.V500).ToPacketTrace().Describe(true);

        await Assert.That(text).Contains($"[Username={UserName}]");
        await Assert.That(text).Contains($"[Password={Password}]");
    }

    /// <summary>Verifies an anonymous CONNECT is not described as if it had credentials.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DescribeShowsAnonymousConnectAsync()
    {
        var text = Inspect(new MqttConnectPacket { ClientId = "anonymous" }, MqttProtocolVersion.V311).ToPacketTrace().Describe();

        await Assert.That(text).Contains("[ClientId=anonymous]");
        await Assert.That(text).DoesNotContain("***");
    }

    /// <summary>Verifies redaction removes credentials from the packet and its raw bytes.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RedactCredentialsCleansPacketAndRawBytesAsync()
    {
        var options = new MqttPacketTraceOptions { RedactCredentials = true };
        var mask = "***"u8.ToArray();
        foreach (var packet in CreateCredentialPackets())
        {
            var args = Inspect(packet, MqttProtocolVersion.V500);
            var trace = args.ToPacketTrace(options);

            await Assert.That(trace.Raw.IsEmpty).IsTrue();
            await Assert.That(trace.Length).IsEqualTo(args.Buffer.Length);
            await Assert.That(trace.Describe(true)).DoesNotContain(Token);
        }

        var connect = (MqttConnectPacket)Inspect(CreateCredentialPackets()[0], MqttProtocolVersion.V500).ToPacketTrace(options).Packet!;
        await Assert.That(connect.Username).IsEqualTo("***");
        await Assert.That(connect.Password).IsEquivalentTo(mask);
        await Assert.That(connect.AuthenticationData).IsEquivalentTo(mask);
    }

    /// <summary>Verifies redaction keeps packets that carry no credentials.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RedactCredentialsKeepsOtherPacketsAsync()
    {
        var options = new MqttPacketTraceOptions { RedactCredentials = true };
        var publish = Inspect(new MqttPublishPacket { Topic = Topic }, MqttProtocolVersion.V500);
        var anonymous = Inspect(new MqttConnectPacket { ClientId = "anonymous" }, MqttProtocolVersion.V311).ToPacketTrace(options);
        var damaged = new InspectMqttPacketEventArgs(MqttPacketFlowDirection.Outbound, [0x10, 0x01, 0x01]).ToPacketTrace(options);

        await Assert.That(publish.ToPacketTrace(options).Raw.ToArray()).IsEquivalentTo(publish.Buffer);
        await Assert.That(((MqttConnectPacket)anonymous.Packet!).Password).IsNull();
        await Assert.That(damaged.Raw.IsEmpty).IsTrue();
    }

    /// <summary>Verifies a CONNECT packet selects the version of the packets that follow it.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task DecodePacketsFollowsConnectVersionAsync(bool asynchronous)
    {
        InspectMqttPacketEventArgs[] packets =
        [
            Inspect(new MqttConnectPacket { ClientId = "v3" }, MqttProtocolVersion.V311),
            Inspect(new MqttPublishPacket { Topic = Topic, Payload = new([0x7F]) }, MqttProtocolVersion.V311),
        ];
        var source = Signal.FromEnumerable(packets);
        var traces = await (asynchronous
            ? source.ToSignal().DecodePackets().ToObservable()
            : source.DecodePackets()).CollectAsync(Timeout);

        await Assert.That(traces.Count).IsEqualTo(packets.Length);
        await Assert.That(((MqttPublishPacket)traces[1].Packet!).Payload.Length).IsEqualTo(1);
    }

    /// <summary>Verifies the version of a connection that already exists can be given.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task DecodePacketsUsesGivenVersionAsync(bool asynchronous)
    {
        var source = Signal.Emit(
            Inspect(new MqttPublishPacket { Topic = Topic, Payload = new([0x7F]) }, MqttProtocolVersion.V311));
        var traces = await (asynchronous
            ? source.ToSignal().DecodePackets(MqttProtocolVersion.V311).ToObservable()
            : source.DecodePackets(MqttProtocolVersion.V311)).CollectAsync(Timeout);

        await Assert.That(((MqttPublishPacket)traces[0].Packet!).Payload.Length).IsEqualTo(1);
    }

    /// <summary>Verifies an unknown protocol version is rejected early.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task OptionsRejectUnknownVersionAsync() =>
        await Assert.That(static () => new MqttPacketTraceOptions { ProtocolVersion = MqttProtocolVersion.Unknown })
            .Throws<ArgumentException>();

    /// <summary>Verifies packets are filtered by type.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task WherePacketTypeKeepsRequestedPacketsAsync(bool asynchronous)
    {
        var source = Signal.FromEnumerable(
        [
            Inspect(MqttPingReqPacket.Instance, MqttProtocolVersion.V500),
            Inspect(new MqttPublishPacket { Topic = Topic }, MqttProtocolVersion.V500),
            Inspect(MqttPingRespPacket.Instance, MqttProtocolVersion.V500),
        ]).DecodePackets();
        var traces = await (asynchronous
            ? source.ToSignal().WherePacketType(MqttControlPacketType.PingReq, MqttControlPacketType.PingResp).ToObservable()
            : source.WherePacketType(MqttControlPacketType.PingReq, MqttControlPacketType.PingResp)).CollectAsync(Timeout);

        await Assert.That(string.Join(',', traces.ConvertAll(static trace => trace.Name))).IsEqualTo("PINGREQ,PINGRESP");
    }

    /// <summary>Verifies concurrent sent and received packets are delivered one at a time and without loss.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task DecodePacketsSerializesConcurrentDirectionsAsync(bool asynchronous)
    {
        var client = new InspectableClientEvents();
        var active = 0;
        var overlaps = 0;
        var received = 0;
        void OnTrace(MqttPacketTrace trace)
        {
            overlaps += Interlocked.Increment(ref active) - 1;
            if (trace.DecodeError is not null)
            {
                return;
            }

            received++;
            _ = Interlocked.Decrement(ref active);
        }

        using var subscription = asynchronous
            ? client.Observe().DecodePackets().ToObservable().Subscribe(OnTrace)
            : client.Packets().DecodePackets().Subscribe(OnTrace);
        var packet = Inspect(MqttPingReqPacket.Instance, MqttProtocolVersion.V500);
        await Task.WhenAll(
            Task.Run(() => client.RaiseAsync(packet, ConcurrentPackets)),
            Task.Run(() => client.RaiseAsync(packet, ConcurrentPackets))).WaitAsync(Timeout);

        await Assert.That(overlaps).IsEqualTo(0);
        await Assert.That(received).IsEqualTo(ConcurrentPackets + ConcurrentPackets);
    }

    /// <summary>Verifies errors and disposal pass through the asynchronous decoder.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task DecodePacketsForwardsAsynchronousErrorsAsync()
    {
        var failure = new InvalidOperationException("resumable");
        var source = SignalAsync.Create<InspectMqttPacketEventArgs>(async (observer, cancellationToken) =>
        {
            await observer.OnErrorResumeAsync(failure, cancellationToken);
            return observer;
        });
        var observer = new RecordingObserverAsync<MqttPacketTrace>();
        await using (await source.DecodePackets().SubscribeAsync(observer, CancellationToken.None))
        {
            await Assert.That(observer.Errors).Contains(failure);
        }

        await Assert.That(observer.IsDisposed).IsTrue();
    }

    /// <summary>Verifies a client reports the packets of a real session.</summary>
    /// <param name="asynchronous">Whether to use asynchronous observables.</param>
    /// <returns>The test task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TracePacketsReportsLiveTrafficAsync(bool asynchronous)
    {
        await using var broker = await LiveMqttBroker.StartAsync();
        var acknowledged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var names = new List<string>();
        void OnTrace(MqttPacketTrace trace)
        {
            names.Add($"{trace.Direction} {trace.Name}");
            if (trace.PacketType == MqttControlPacketType.PubAck)
            {
                _ = acknowledged.TrySetResult();
            }
        }

        using var subscription = asynchronous
            ? broker.BridgeClient.ObserveTracePackets().ToObservable().Subscribe(OnTrace)
            : broker.BridgeClient.TracePackets().Subscribe(OnTrace);
        _ = await broker.ConnectClientsAsync();
        _ = await broker.BridgeClient.PublishAsync(
            new MqttApplicationMessage { Topic = Topic, QualityOfServiceLevel = MqttQualityOfServiceLevel.AtLeastOnce });
        await acknowledged.Task.WaitAsync(Timeout);

        await Assert.That(string.Join(',', names)).IsEqualTo("Outbound CONNECT,Inbound CONNACK,Outbound PUBLISH,Inbound PUBACK");
    }

    /// <summary>Verifies missing arguments are rejected.</summary>
    /// <returns>The test task.</returns>
    [Test]
    public async Task RejectsMissingArgumentsAsync()
    {
        var args = Inspect(MqttPingReqPacket.Instance, MqttProtocolVersion.V500);
        var source = Signal.Emit(args);

        await Assert.That(() => args.ToPacketTrace(null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => ((InspectMqttPacketEventArgs)null!).ToPacketTrace()).Throws<ArgumentNullException>();
        await Assert.That(() => source.DecodePackets(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => source.ToSignal().DecodePackets(null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => ((IObservable<InspectMqttPacketEventArgs>)null!).DecodePackets()).Throws<ArgumentNullException>();
        await Assert.That(static () => ((IObservableAsync<InspectMqttPacketEventArgs>)null!).DecodePackets()).Throws<ArgumentNullException>();
        await Assert.That(() => source.DecodePackets().WherePacketType(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => source.ToSignal().DecodePackets().WherePacketType(null!)).Throws<ArgumentNullException>();
    }

    /// <summary>Creates one packet of each type that carries credentials.</summary>
    /// <returns>The packets.</returns>
    private static MqttPacket[] CreateCredentialPackets() =>
    [
        new MqttConnectPacket { ClientId = "secured", Username = UserName, Password = [.. "secret-password"u8], AuthenticationData = [.. TokenBytes], AuthenticationMethod = AuthenticationMethod },
        new MqttConnAckPacket { AuthenticationMethod = AuthenticationMethod, AuthenticationData = [.. TokenBytes] },
        new MqttAuthPacket { AuthenticationMethod = AuthenticationMethod, AuthenticationData = [.. TokenBytes] },
    ];

    /// <summary>Encodes a packet as if the client had sent it.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="version">The protocol version.</param>
    /// <returns>The inspected packet.</returns>
    private static InspectMqttPacketEventArgs Inspect(MqttPacket packet, MqttProtocolVersion version) =>
        new(
            MqttPacketFlowDirection.Outbound,
            new MqttPacketFormatterAdapter(version, new(BufferSize, BufferSize)).Encode(packet).ToArray());

    /// <summary>Raises packet inspection events without a network connection.</summary>
    private sealed class InspectableClientEvents
    {
        /// <summary>The attached handlers.</summary>
        private Func<InspectMqttPacketEventArgs, ValueTask>? _handler;

        /// <summary>Observes packets.</summary>
        /// <returns>The packets.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<InspectMqttPacketEventArgs> Packets() => Signal.Create<InspectMqttPacketEventArgs>(observer =>
        {
            _handler = args =>
            {
                observer.OnNext(args);
                return default;
            };
            return new CancellationTokenSource();
        });

        /// <summary>Observes packets asynchronously.</summary>
        /// <returns>The packets.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservableAsync<InspectMqttPacketEventArgs> Observe() => SignalAsync.Create<InspectMqttPacketEventArgs>((observer, cancellationToken) =>
        {
            _handler = args => observer.OnNextAsync(args, cancellationToken);
            return new ValueTask<IAsyncDisposable>(observer);
        });

        /// <summary>Raises a packet repeatedly.</summary>
        /// <param name="args">The packet.</param>
        /// <param name="count">The number of notifications.</param>
        /// <returns>The task that completes when all notifications have been delivered.</returns>
        internal async Task RaiseAsync(InspectMqttPacketEventArgs args, int count)
        {
            for (var index = 0; index < count; index++)
            {
                await _handler!(args);
            }
        }
    }
}
