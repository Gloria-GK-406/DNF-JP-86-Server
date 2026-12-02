using System.Collections.Immutable;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

/// <summary>Projects the selected character's usage quotas to its own session, one family at a time.</summary>
/// <remarks>Only when the frames after the completion marker are sent; the family order is the entry's frame order.</remarks>
internal sealed class UsageQuotaEntryParticipant : ISessionEntryParticipant
{
    private static readonly ImmutableArray<UsageQuotaFamily> Families =
    [
        UsageQuotaFamily.DimensionDungeon,
        UsageQuotaFamily.MirrorDungeon,
        UsageQuotaFamily.DespairTower,
        UsageQuotaFamily.AltarDungeon,
        UsageQuotaFamily.TournamentDungeon,
        UsageQuotaFamily.HerasDungeon,
        UsageQuotaFamily.LostLand,
        UsageQuotaFamily.GoldSilverHorn,
    ];

    public SessionEntrySlot Slot => SessionEntrySlots.UsageQuotas;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames) return;
        var session = context.Session;
        foreach (var family in Families)
            await context.Frames.NotifyAsync(new NotificationAudience.TheseSessions([session]),
                new UsageQuotaViewChanged(session.CharacterId, family), cancellationToken).ConfigureAwait(false);
    }
}
