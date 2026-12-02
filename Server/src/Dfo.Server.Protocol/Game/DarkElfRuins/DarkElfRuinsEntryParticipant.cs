using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.DarkElfRuins;

/// <summary>Recovers the selected character's dark elf ruins rewards and primes the ruins license records.</summary>
/// <remarks>
/// Its transaction protects the selected session as the reward recovery always has. The selection is read in the
/// same transaction, after the recovery, so the frames show what the recovery left.
/// </remarks>
internal sealed class DarkElfRuinsEntryParticipant(IDarkElfRuinsDomainService ruins) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.Ruins;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var session = context.Session;
        await ruins.RecoverRewardsAsync(session, cancellationToken).ConfigureAwait(false);
        if (!context.SendsTrailingFrames) return;
        // A21 snapshots its global license records into the local seat before the first
        // selection response. A later 02F7 replaces only the global records, so prime them
        // during login as well as refreshing them when selection is requested.
        var selection = await ruins.SelectionAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
        await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(RuinsProjection.Selection(selection), []),
            cancellationToken).ConfigureAwait(false);
    }
}
