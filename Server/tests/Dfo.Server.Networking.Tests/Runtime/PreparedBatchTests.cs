using System.Buffers;
using System.Net;
using System.Reflection;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Networking.Outbound;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Networking.Tests.Outbound;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TouchSocket.Sockets;

namespace Dfo.Server.Networking.Tests.Runtime;

/// <summary>
/// A prepared batch as the outbox registers it (TASK-23 ruling 1): encoded whole on the job with the real
/// encoder registry, all of it or none, for exactly the context the caller captured; whether that context
/// is still the connection is decided when the sender delivers (RQ-035).
/// </summary>
public sealed class PreparedBatchTests
{
    [Theory]
    [InlineData("missing")]
    [InlineData("endpoint")]
    [InlineData("oversize")]
    public async Task A_late_registration_endpoint_or_actual_frame_limit_failure_sends_nothing(string failure)
    {
        var registry = new TouchSocketConnectionRegistry();
        var transport = Session("original"); var context = registry.Add(transport, NetworkEndpointKind.Game);
        var services = new ServiceCollection();
        services.AddServerMessageEncoder<Probe, ProbeEncoder>(NetworkEndpointKind.Game);
        if (failure != "missing")
            services.AddServerMessageEncoder<Other, OtherEncoder>(failure == "endpoint" ? NetworkEndpointKind.Channel : NetworkEndpointKind.Game);
        services.AddSingleton<ServerMessageEncoderRegistry>();
        using var provider = services.BuildServiceProvider();
        await using var host = Host(registry, provider);
        await host.RunAsync(async () => await Assert.ThrowsAnyAsync<Exception>(async () => await host.Sender.SendBatchAsync(context,
            [new Probe(0), new Other(failure == "oversize" ? 1_048_577 : 1)], default)));
        Assert.Empty(host.Entries);
    }

    [Theory]
    [InlineData("pets")]
    [InlineData("skills")]
    [InlineData("extras")]
    [InlineData("avatar")]
    public async Task Actual_game_encoder_late_invalid_pet_skill_extra_or_avatar_sends_no_reset(string invalid)
    {
        // Network tests cannot reference Protocol internals. Resolve the actual registered CLR encoders,
        // rather than copying their byte rules into a stand-in encoder.
        var assembly = typeof(Dfo.Server.Protocol.ProtocolModule).Assembly;
        Type MessageType(string name) => assembly.GetType("Dfo.Server.Protocol.Game.StateSynchronization." + name, true)!;
        IServerNetworkMessage message;
        if (invalid == "pets")
            message = (IServerNetworkMessage)Activator.CreateInstance(MessageType("CreatureListMessage"),
                [Enumerable.Range(0, 256).Select(i => new CharacterPetRuntimeState(i, 50, 0, 0, 0, 0, 1, [], 0)).ToArray()])!;
        else if (invalid == "avatar")
            message = (IServerNetworkMessage)Activator.CreateInstance(MessageType("InventorySnapshotMessage"),
                new object[] { new InventoryContainerState(InventoryContainerType.Avatar, 0,
                    [new InventoryItemState(new(1), 0, StackableItemCore.Create(8, 1000, 1))]),
                    Array.Empty<InventoryRuntimeValueState>(), Array.Empty<InventoryRuntimeValueState>(), (ushort)0, 0, DateTimeOffset.UnixEpoch })!;
        else
        {
            var skills = invalid == "skills"
                ? Enumerable.Range(0, 256).Select(i => new CharacterSkillState(checked((short)i), 1, 1, [])).ToArray()
                : [new CharacterSkillState(0, 1, 1, new byte[256])];
            message = (IServerNetworkMessage)Activator.CreateInstance(assembly.GetType("Dfo.Server.Protocol.Game.SkillStateMessage", true)!,
                [new CharacterSkillsEntryState([new(0, skills), new(1, [])], [], new(0, 0), null, null, new(0, 0, 0, 0))])!;
        }
        var encoderType = assembly.GetType("Dfo.Server.Protocol.Game.GameNotiStateSynchronizationEncoder`1", true)!
            .MakeGenericType(message.GetType());
        var services = new ServiceCollection();
        services.AddServerMessageEncoder<Probe, ProbeEncoder>(NetworkEndpointKind.Game);
        services.AddSingleton(encoderType); services.AddSingleton(new ServerMessageEncoderRegistration(message.GetType(), encoderType, NetworkEndpointKind.Game));
        services.AddSingleton<ServerMessageEncoderRegistry>();
        using var provider = services.BuildServiceProvider();
        var registry = new TouchSocketConnectionRegistry(); var transport = Session("actual");
        var context = registry.Add(transport, NetworkEndpointKind.Game);
        await using var host = Host(registry, provider);
        await host.RunAsync(async () =>
            await Assert.ThrowsAnyAsync<Exception>(async () => await host.Sender.SendBatchAsync(context, [new Probe(0), message], default)));
        Assert.Empty(host.Entries);
    }

    [Fact]
    public async Task Equal_id_context_replacement_is_refused_and_encoding_time_replacement_keeps_the_old_transport()
    {
        var registry = new TouchSocketConnectionRegistry(); var old = Session("same"); var replacement = Session("same");
        var original = registry.Add(old, NetworkEndpointKind.Game);
        var encoder = new ReplacingEncoder { OnEncode = () => { registry.TryRemove(original.ConnectionId, out _); registry.Add(replacement, NetworkEndpointKind.Game); } };
        var services = new ServiceCollection();
        services.AddServerMessageEncoder<Probe, ReplacingEncoder>(NetworkEndpointKind.Game); services.AddSingleton(encoder);
        services.AddSingleton<ServerMessageEncoderRegistry>();
        using var provider = services.BuildServiceProvider();
        var observer = new RecordingObserver();
        await using var sender = new OutboundSender(new TouchSocketOutboundTransport(registry), [observer],
            NullLogger<OutboundSender>.Instance, OutboundSendOptions.Default);
        await using var host = Host(registry, provider, sender);
        // Registered against the captured context, whatever the registry holds by then.
        await host.RunAsync(async () =>
        {
            await host.Sender.SendBatchAsync(original, [new Probe(1), new Probe(2)], default);
            await host.Sender.SendBatchAsync(original, [new Probe(3)], default);
        });
        await observer.WaitForAsync(2);
        Assert.All(host.Entries, entry => Assert.Same(original, entry.Connection));
        Assert.All(host.Entries, entry => Assert.Equal(OutboundOutcome.Stale, observer.OutcomeOf(entry)));
        Assert.Empty(((SessionProxy)(object)replacement).Frames);
        Assert.Empty(((SessionProxy)(object)old).Frames);
    }

    /// <remarks>
    /// The transport-failure half moved to the sender: a connection that fails part way through is
    /// closed and its later entries are discarded (OutboundSenderTests.A_delivery_that_exceeds_its_deadline_closes_the_connection,
    /// OutboundRealSocketTests).
    /// </remarks>
    [Fact]
    public async Task Buffers_are_owned_and_transport_failure_can_stop_a_partially_sent_batch()
    {
        var registry = new TouchSocketConnectionRegistry(); var transport = Session("buffers");
        var context = registry.Add(transport, NetworkEndpointKind.Game);
        var services = new ServiceCollection(); services.AddServerMessageEncoder<Probe, ReusedBufferEncoder>(NetworkEndpointKind.Game);
        services.AddSingleton<ServerMessageEncoderRegistry>(); using var provider = services.BuildServiceProvider();
        await using var host = Host(registry, provider);
        await host.RunAsync(async () => await host.Sender.SendBatchAsync(context, [new Probe(1), new Probe(2)], default));
        Assert.Equal(new byte[] { 1, 2 }, Assert.Single(host.Entries).Frames.ToArray());
    }
    [Fact]
    public async Task A_late_encoding_failure_sends_no_earlier_reset_frame()
    {
        var registry = new TouchSocketConnectionRegistry();
        var transport = Session("original");
        var context = registry.Add(transport, NetworkEndpointKind.Game);
        using var provider = Provider();
        await using var host = Host(registry, provider);
        await host.RunAsync(async () => await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await host.Sender.SendBatchAsync(context, [new Probe(0), new Probe(-1)], default)));
        Assert.Empty(host.Entries);
    }

    private static OutboxRegistrationHost Host(TouchSocketConnectionRegistry registry, ServiceProvider encoders, IOutboundSender? sender = null) =>
        new(registry, new RegistryOutboundEncoder(encoders.GetRequiredService<ServerMessageEncoderRegistry>(),
            NullLogger<RegistryOutboundEncoder>.Instance), sender);

    private static ServiceProvider Provider()
    {
        var services = new ServiceCollection();
        services.AddServerMessageEncoder<Probe, ProbeEncoder>(NetworkEndpointKind.Game);
        services.AddSingleton<ServerMessageEncoderRegistry>();
        return services.BuildServiceProvider();
    }

    private sealed record Probe(int Value) : IServerNetworkMessage
    {
        public ServerMessageType MessageType => ServerMessageType.GameStateSynchronization;
    }
    private sealed record Other(int Length) : IServerNetworkMessage { public ServerMessageType MessageType => ServerMessageType.GameStateSynchronization; }
    private sealed class OtherEncoder : ServerMessageEncoder<Other> { protected override IReadOnlyList<byte[]> EncodeMessage(Other message) => [new byte[message.Length]]; }
    private sealed class ReplacingEncoder : ServerMessageEncoder<Probe>
    {
        public Action? OnEncode { get; set; }
        protected override IReadOnlyList<byte[]> EncodeMessage(Probe message)
        { var action = OnEncode; OnEncode = null; action?.Invoke(); return [[checked((byte)message.Value)]]; }
    }
    private sealed class ReusedBufferEncoder : ServerMessageEncoder<Probe>
    {
        private readonly byte[] buffer = new byte[1];
        protected override IReadOnlyList<byte[]> EncodeMessage(Probe message) { buffer[0] = checked((byte)message.Value); return [buffer]; }
    }
    private sealed class ProbeEncoder : ServerMessageEncoder<Probe>
    {
        protected override IReadOnlyList<byte[]> EncodeMessage(Probe message) => message.Value < 0
            ? throw new InvalidDataException("late encoding") : [[0, 0, 0, checked((byte)message.Value)]];
    }
    public interface ITestSession : ITcpSession, ITcpSessionClient;
    private static ITestSession Session(string id)
    {
        var result = DispatchProxy.Create<ITestSession, SessionProxy>();
        ((SessionProxy)(object)result).Id = id;
        return result;
    }
    public class SessionProxy : DispatchProxy
    {
        public string Id { get; set; } = "";
        public List<byte[]> Frames { get; } = [];
        public int FailAfter { get; set; } = int.MaxValue;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_Id") return Id;
            if (method.Name is "get_LocalEndPoint" or "get_RemoteEndPoint")
                return new IPEndPoint(IPAddress.Loopback, 10011);
            if (method.Name == "SendAsync")
            {
                if (Frames.Count >= FailAfter) throw new IOException("transport gone after a partial projection");
                Frames.Add(((ReadOnlySequence<byte>)args![0]!).ToArray());
                return method.ReturnType == typeof(ValueTask) ? ValueTask.CompletedTask : Task.CompletedTask;
            }
            throw new NotSupportedException(method.Name);
        }
    }
}
