using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

public sealed record RefreshDailyChallengeSessionCommand(DateTimeOffset Period, SelectedSessionIdentity Session) : ICommand<bool>;

internal sealed class RefreshDailyChallengeSessionCommandHandler(
    ISelectedSessionRefreshDomainService refresh, ICharacterDomainService characters,
    IDailyChallengeDomainService challenges, ICommandWorkUnits units, ICommandProjections projections)
    : ICommandHandler<RefreshDailyChallengeSessionCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, RefreshDailyChallengeSessionCommand command,
        CancellationToken ct)
    {
        const SelectedSessionRefreshTopic topic = SelectedSessionRefreshTopic.DailyChallenge;
        var session = command.Session;
        var state = new PeriodRefreshState(command.Period);
        if (!refresh.IsCurrent(topic, command.Period, session) || !refresh.NeedsRefresh(topic, session, state)) return false;
        var prepared = await units.WriteAsync(context, new("daily-challenge.refresh", [new SelectedSessionRecipient(session, null)]),
            async (_, token) =>
            {
                if (!refresh.IsCurrent(topic, command.Period, session)) return false;
                var progress = await characters.Get(session.CharacterId).ProgressAsync(token).ConfigureAwait(false);
                if (progress is null) return false;
                await challenges.PrepareAsync(session.CharacterId, progress.Level, command.Period, token).ConfigureAwait(false);
                return true;
            }, ct).ConfigureAwait(false);
        if (!prepared || !refresh.IsCurrent(topic, command.Period, session)) return false;
        var result = await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
            new DailyChallengeViewChanged(session.CharacterId, command.Period.UtcTicks, null)
                { QuestVisibilityChanged = true }, ct).ConfigureAwait(false);
        return result.Attempts.Any(attempt => attempt.CharacterId == session.CharacterId
                && attempt.Outcome == NotificationOutcome.Registered && attempt.RegistrationAccepted)
            && refresh.MarkRegistered(topic, command.Period, session, state);
    }
}
