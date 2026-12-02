using System.Reflection;
using System.Reflection.Emit;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Application.Execution.Outbox;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dfo.Server.Application.Tests.Execution.Outbox;

[Trait("Category", "Unit")]
public sealed class GhostSessionOutboxTests
{
    [Fact]
    public void Completion_drops_the_old_role_and_preserves_new_role_reply_and_close()
    {
        TestGameplay.Run(() =>
        {
            var bindings = new SelectedSessionBindings();
            var mailbox = new GhostSessionMailbox();
            var outbox = new GameplayOutbox(NullLogger<GameplayOutbox>.Instance, bindings, mailbox);
            var connection = new NetworkConnectionContext(new("same-connection"), NetworkEndpointKind.Game, 10011);
            var old = SelectedSessionIdentity.Create(new(1), new(1), connection.ConnectionId, 1, connection.ListenerPort);
            var next = SelectedSessionIdentity.Create(new(1), new(2), connection.ConnectionId, 2, connection.ListenerPort);
            bindings.Bind(connection, old);
            var original = bindings.Freeze(connection, null)!.Value;
            var beforeSwitch = Batch(connection, 1);
            outbox.Register(beforeSwitch);
            var rejected = new NetworkConnectionContext(new("rolled-back"), NetworkEndpointKind.Game, 10011);
            var otherOld = SelectedSessionIdentity.Create(new(3), new(3), rejected.ConnectionId, 3, rejected.ListenerPort);
            bindings.Bind(rejected, otherOld);
            using (var unit = outbox.BeginUnit())
            {
                outbox.Register(Batch(rejected, 2));
                unit.Rollback();
            }
            bindings.Release(rejected, otherOld);

            bindings.Release(connection, old);
            bindings.Bind(connection, next);
            bindings.Release(connection, old);
            var current = bindings.Freeze(connection, null)!.Value;
            Assert.Equal(original.Slot, current.Slot);
            Assert.False(bindings.IsCurrent(original));
            Assert.True(bindings.IsCurrent(current));
            Assert.Equal(original, bindings.Freeze(connection, old));

            var resolved = Batch(connection, 3);
            var explicitlyOld = Batch(connection, 4);
            var reply = Batch(connection, 5);
            outbox.Register(resolved);
            outbox.Register(explicitlyOld, old, connectionOnly: false);
            outbox.Register(reply, null, connectionOnly: true);
            outbox.RequestClose(connection);

            var completed = outbox.Complete(failed: false, source: null);
            Assert.Equal(new[] { resolved, reply }, completed.Take(2));
            Assert.True(completed[2].IsClose);
            Assert.Equal([old], mailbox.Take());
        });
    }

    [Fact]
    public Task A_missing_exact_target_survives_only_committed_registration_and_is_collected_once() =>
        TestGameplay.RunAsync(async () =>
        {
            var mailbox = new GhostSessionMailbox();
            var outbox = new GameplayOutbox(NullLogger<GameplayOutbox>.Instance, new SelectedSessionBindings(), mailbox);
            var old = SelectedSessionIdentity.Create(new(1), new(1), new("retired"), 1, 10011);
            var rolledBack = old with { ConnectionGeneration = 2 };
            var uncertain = old with { ConnectionGeneration = 3 };
            using (var unit = outbox.BeginUnit())
            {
                outbox.RegisterMissingSession(rolledBack);
                unit.Rollback();
            }
            using (var unit = outbox.BeginUnit())
            {
                outbox.RegisterMissingSession(uncertain);
                unit.MarkUncertain();
            }
            using (var unit = outbox.BeginUnit())
            {
                outbox.RegisterMissingSession(old);
                await unit.CommitAsync(default);
            }
            outbox.RegisterMissingSession(old);

            Assert.Empty(mailbox.Take());
            Assert.Empty(outbox.Complete(failed: false, source: null));
            Assert.Equal([old], mailbox.Take());
        });

    [Theory]
    [InlineData(OutboundDelivery.Required)]
    [InlineData(OutboundDelivery.BestEffort)]
    public void A_missing_group_member_inherits_its_delivery_policy(OutboundDelivery candidate)
    {
        TestGameplay.Run(() =>
        {
            var bindings = new SelectedSessionBindings();
            var mailbox = new GhostSessionMailbox();
            var outbox = new GameplayOutbox(NullLogger<GameplayOutbox>.Instance, bindings, mailbox);
            var first = new NetworkConnectionContext(new("first"), NetworkEndpointKind.Game, 10011);
            var old = new NetworkConnectionContext(new("old"), NetworkEndpointKind.Game, 10011);
            var next = new NetworkConnectionContext(new("next"), NetworkEndpointKind.Game, 10011);
            var session = SelectedSessionIdentity.Create(new(1), new(1), old.ConnectionId, 1, old.ListenerPort);
            bindings.Bind(old, session);
            using (outbox.OpenGroup("cross-connection", OutboundDelivery.Required))
            {
                outbox.Register(Batch(first, 1));
                outbox.Register(Batch(old, 2, candidate));
                outbox.Register(Batch(next, 3));
                outbox.RequestClose(old);
            }
            bindings.Release(old, session);

            var entries = outbox.Complete(failed: false, source: null);
            Assert.Equal([1, 3, 0], entries.Select(entry => entry.Order?.Sequence ?? 0));
            var before = entries[0].Order!.Value;
            Assert.False(before.Group.IsAfterUndeliveredRequired(before.Sequence));
            Assert.Equal(candidate == OutboundDelivery.Required, before.Group.IsAfterUndeliveredRequired(3));
            Assert.True(entries[2].IsClose);
            Assert.Equal([session], mailbox.Take());
        });
    }

    [Fact]
    public void The_new_ghost_check_and_deduplication_do_not_allocate_at_completion()
    {
        TestGameplay.Run(() =>
        {
            var bindings = new SelectedSessionBindings();
            var mailbox = new GhostSessionMailbox();
            var outbox = new GameplayOutbox(NullLogger<GameplayOutbox>.Instance, bindings, mailbox);
            var connection = new NetworkConnectionContext(new("retired"), NetworkEndpointKind.Game, 10011);
            var session = SelectedSessionIdentity.Create(new(1), new(1), connection.ConnectionId, 1, connection.ListenerPort);
            bindings.Bind(connection, session);
            var frozen = bindings.Freeze(connection, session);
            bindings.Release(connection, session);
            mailbox.Reserve(1);
            Assert.True(outbox.TryCollectGhost(frozen));
            mailbox.Take();

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var index = 0; index < 32; index++)
                _ = outbox.TryCollectGhost(frozen);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(0, allocated);
            Assert.Equal([session], mailbox.Take());
        });
    }

    [Fact]
    public void Completion_checks_only_the_frozen_target_array_and_prepared_set()
    {
        var collect = Calls(typeof(GameplayOutbox), nameof(GameplayOutbox.TryCollectGhost));
        Assert.Contains(collect, call => call.DeclaringType == typeof(SelectedSessionBindings) && call.Name == "IsCurrent");
        Assert.Contains(collect, call => call.DeclaringType == typeof(GhostSessionMailbox) && call.Name == "Add");
        Assert.All(collect, call => Assert.Contains(call.DeclaringType, new[]
        {
            typeof(SelectedSessionBinding?), typeof(SelectedSessionBinding), typeof(SelectedSessionBindings),
            typeof(GhostSessionMailbox), typeof(GameplayOutbox),
        }));
        Assert.All(Calls(typeof(SelectedSessionBindings), nameof(SelectedSessionBindings.IsCurrent)),
            call => Assert.Equal(typeof(SelectedSessionBinding), call.DeclaringType));
        Assert.All(Calls(typeof(GhostSessionMailbox), nameof(GhostSessionMailbox.Add)),
            call => Assert.Contains(call.DeclaringType, new[] { typeof(HashSet<SelectedSessionIdentity>), typeof(GameplayWriteAssertion) }));
    }

    private static IReadOnlyList<MethodBase> Calls(Type owner, string name)
    {
        var method = owner.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        var il = method.GetMethodBody()!.GetILAsByteArray()!;
        var calls = new List<MethodBase>();
        for (var offset = 0; offset < il.Length;)
        {
            var code = il[offset] == 0xFE ? (short)(0xFE00 | il[offset + 1]) : il[offset];
            var operation = GameplayWriteEntryTableTests.OpCodesByValue[code];
            offset += operation.Size;
            if (operation.OperandType == OperandType.InlineMethod)
                calls.Add(method.Module.ResolveMethod(BitConverter.ToInt32(il, offset))!);
            offset += GameplayWriteEntryTableTests.OperandSize(operation.OperandType, il, offset);
        }
        return calls;
    }

    internal static OutboundEntry Batch(NetworkConnectionContext connection, byte marker,
        OutboundDelivery delivery = OutboundDelivery.Required) =>
        OutboundEntry.Batch(connection, [new Message()], [marker], delivery);

    private sealed record Message : IServerNetworkMessage
    {
        public ServerMessageType MessageType => (ServerMessageType)1;
    }
}
