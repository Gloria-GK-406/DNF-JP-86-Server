using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.GuildAttendance;

/// <summary>Awards a guild member its daily attendance contribution and shows it what it received.</summary>
/// <remarks>
/// Only for a guild member in the world; anyone else opens no unit. A failure to award rolls back the award and is
/// logged; the entry continues. What was awarded goes out only while the member is still in the world.
/// </remarks>
internal sealed class GuildContributionEntryParticipant(IGuildContributionDomainService contributions,
    ISelectedSessionDomainService sessions, TimeProvider clock, ILogger<GuildContributionEntryParticipant> logger) : ISessionEntryParticipant
{
    internal const string UnitName = "GuildDailyContribution";

    public SessionEntrySlot Slot => SessionEntrySlots.GuildContribution;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (context.Snapshot.CharacterEntry.GuildMember is not null && sessions.IsInWorld(context.Session))
            context.Then(new Award(contributions, sessions, clock, logger));
        return ValueTask.CompletedTask;
    }

    private sealed class Award(IGuildContributionDomainService contributions, ISelectedSessionDomainService sessions,
        TimeProvider clock, ILogger logger) : ISessionEntryStep
    {
        private const GuildDailyContributionKind Kind = GuildDailyContributionKind.Attendance;

        public string UnitName => GuildContributionEntryParticipant.UnitName;

        public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
        {
            var session = context.Session;
            IReadOnlyList<IGameServerMessage> awarded;
            try
            {
                var receipt = await contributions.AwardDailyAsync(session, Kind, cancellationToken).ConfigureAwait(false);
                awarded = ItemGrantWireProjection.InventoryFrames(receipt, clock.GetUtcNow());
            }
            catch (Exception error) when (error is not OperationCanceledException && !TransactionOutcomeUncertainException.Contains(error))
            {
                logger.LogWarning(error, "Could not award guild {Kind} contribution to {Character}", Kind, session.CharacterId.Value);
                context.Decline(error);
                return;
            }

            if (awarded.Count > 0 && sessions.IsInWorld(session))
                await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(awarded, []), cancellationToken)
                    .ConfigureAwait(false);
        }
    }
}
