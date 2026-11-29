using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;

namespace Dfo.Server.Application.Guilds;

public sealed record GuildAttributeBenefitExpired(int BuffId) : INotification<GuildAttributeBenefitExpired>;
public sealed record GuildVolunteerInvalidation(IReadOnlyList<CharacterId> Removed, bool ClearRental)
    : INotification<GuildVolunteerInvalidation>;

internal sealed class GuildContentExpirationTask(
    GuildBenefitDomainService benefits, IGuildMembershipQueryDomainService guilds, ICommandWorkUnits units, ICommandProjections projections, TimeProvider clock)
    : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(
        CommandExecutionContext execution, ScheduledTaskContext scheduled, CancellationToken ct)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var affected = await units.WriteAsync(execution, new("guild.content.expiration", []), async (_, token) =>
        {
            var entries = await benefits.RemoveExpiredAsync(now, 64, token).ConfigureAwait(false);
            var recipients = new List<(GuildExpiredContent Content, IReadOnlyList<CharacterId> Members)>();
            foreach (var expired in entries)
            {
                if (expired.Kind != GuildContentKind.TemporaryAttributes && expired.Volunteers is null)
                    continue;
                var members = await guilds.ReadMemberIdsAsync(expired.Guild, token).ConfigureAwait(false);
                recipients.Add((expired, members));
            }
            return recipients;
        }, ct).ConfigureAwait(false);

        foreach (var (content, members) in affected)
        {
            var audience = new NotificationAudience.TheseCharacters(members);
            if (content.Volunteers is { } removed)
                await projections.ProjectAsync(audience, new GuildVolunteerInvalidation(removed, true), ct).ConfigureAwait(false);
            else
                await projections.ProjectAsync(audience, new GuildAttributeBenefitExpired(content.Value), ct).ConfigureAwait(false);
        }
        return ScheduledTaskBusinessResult.Success;
    }
}
