using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

/// <summary>Shows the selected character its item usage counts and cooldowns, while it is in the world.</summary>
/// <remarks>
/// Only when the frames after the completion marker are sent. The snapshot is read outside any transaction, as a
/// read needs none; each frame goes out only while the session is still in the world.
/// </remarks>
internal sealed class ItemUsageEntryParticipant(IItemUsageDomainService itemUsage, ISelectedSessionDomainService sessions,
    TimeProvider clock) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.ItemUsage;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames) return;
        var session = context.Session;
        var snapshot = await ItemUsageSnapshotReader.ReadAsync(itemUsage, sessions, clock, session, cancellationToken)
            .ConfigureAwait(false);
        if (!snapshot.IsCurrent || !sessions.IsInWorld(session)) return;
        var messages = ItemUsageCountMessage.FullSnapshot(snapshot.Items).Cast<IGameNotiMessage>()
            .Concat(ItemUsageCooldownProjection.Snapshot(snapshot.Items, snapshot.At));
        foreach (var message in messages)
        {
            if (!sessions.IsInWorld(session)) return;
            await context.Frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
        }
    }
}
