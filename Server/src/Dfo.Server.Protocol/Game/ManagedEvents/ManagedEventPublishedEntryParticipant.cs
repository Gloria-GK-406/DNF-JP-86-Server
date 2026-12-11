using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

/// <summary>
/// Places the frames activities register at <see cref="ManagedEventClientAnchor.PublishedAfterTown"/> right after the
/// town frames of a published selection, when the frames after the completion marker are sent.
/// </summary>
internal sealed class ManagedEventPublishedEntryParticipant(ManagedEventClientProjection projection) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.AfterTown;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct)
    {
        if (!context.SendsTrailingFrames) return;
        var frames = (await projection.ComposeAsync(new ManagedEventClientContext.Published(context.Session,
            context.Snapshot.World.PreparedAt), ct).ConfigureAwait(false)).At(ManagedEventClientAnchor.PublishedAfterTown);
        if (frames.Count > 0)
            await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(frames, []), ct).ConfigureAwait(false);
    }
}
