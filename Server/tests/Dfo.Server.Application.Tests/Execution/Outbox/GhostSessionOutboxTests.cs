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
    public void Observation_preserves_registration_order_and_distinguishes_the_old_role_from_the_connection()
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
            using (var unit = outbox.BeginUnit())
            {
                outbox.Register(Batch(connection, 2));
                unit.Rollback();
            }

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
            Assert.Equal(new[] { beforeSwitch, resolved, explicitlyOld, reply }, completed.Take(4));
            Assert.True(completed[4].IsClose);
            Assert.Equal(2, outbox.ObservedGhosts);
            Assert.Empty(mailbox.Take());
        });
    }

    internal static OutboundEntry Batch(NetworkConnectionContext connection, byte marker,
        OutboundDelivery delivery = OutboundDelivery.Required) =>
        OutboundEntry.Batch(connection, [new Message()], [marker], delivery);

    private sealed record Message : IServerNetworkMessage
    {
        public ServerMessageType MessageType => (ServerMessageType)1;
    }
}
