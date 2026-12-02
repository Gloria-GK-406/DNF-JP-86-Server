using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Protocol.Game.GuildInfo;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.GuildAttendance;

/// <summary>Records a guild member's attendance for the day and the month, and shows the guild panel.</summary>
/// <remarks>
/// Only for a guild member in the world; anyone else opens no unit. Both records share one transaction and one
/// moment, so they settle together. A failure to record rolls back both and is logged; the entry continues without
/// the panel. The panel is read in the same transaction after the records, so it shows them: a change goes to
/// every member in the world, no change only to the member itself with the guild hall frame, and a panel that
/// cannot be read is logged and taken as empty.
/// </remarks>
internal sealed class GuildAttendanceEntryParticipant(IGuildAttendanceDomainService attendance,
    IGuildMonthlyContributionDomainService monthly, IGuildOverviewDomainService overviews, ISelectedSessionDomainService sessions,
    TimeProvider clock, ILogger<GuildAttendanceEntryParticipant> logger) : ISessionEntryParticipant
{
    internal const string UnitName = "RecordGuildAttendance";

    public SessionEntrySlot Slot => SessionEntrySlots.GuildAttendance;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (context.Snapshot.CharacterEntry.GuildMember is not null && sessions.IsInWorld(context.Session))
            context.Then(new Record(attendance, monthly, overviews, clock, logger));
        return ValueTask.CompletedTask;
    }

    private sealed class Record(IGuildAttendanceDomainService attendance, IGuildMonthlyContributionDomainService monthly,
        IGuildOverviewDomainService overviews, TimeProvider clock, ILogger logger) : ISessionEntryStep
    {
        public string UnitName => GuildAttendanceEntryParticipant.UnitName;

        public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
        {
            var session = context.Session;
            bool changed;
            try
            {
                var now = clock.GetUtcNow();
                var attended = await attendance.RecordAttendanceAsync(session.CharacterId, now, cancellationToken).ConfigureAwait(false);
                var contributed = await monthly.RecordAttendanceAsync(session.CharacterId, now, cancellationToken).ConfigureAwait(false);
                changed = attended || contributed;
            }
            catch (Exception error) when (error is not OperationCanceledException && !TransactionOutcomeUncertainException.Contains(error))
            {
                logger.LogWarning(error, "Guild attendance could not be recorded for character {Character}", session.CharacterId.Value);
                context.Decline(error);
                return;
            }

            GuildInfoPanel panel;
            try
            {
                panel = await GuildInfoPanel.ReadAsync(overviews, session.CharacterId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogWarning(error, "Guild attendance was recorded but the panel could not be read for character {Character}",
                    session.CharacterId.Value);
                panel = GuildInfoPanel.Empty;
            }

            if (changed && panel.Members.Count != 0)
            {
                await context.Frames.NotifyAsync(new NotificationAudience.TheseCharacters(
                    panel.Members.Select(member => member.Character).ToArray()), panel, cancellationToken).ConfigureAwait(false);
            }
            else if (panel.FindMember(session.CharacterId) is { } member)
            {
                await context.Frames.RegisterAsync(panel.CreateMessage(member), cancellationToken).ConfigureAwait(false);
                await context.Frames.RegisterAsync(new GuildHallInfoMessage(GuildHallTown.InitialEntranceStage), cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }
}
