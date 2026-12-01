using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Parties;

/// <summary>The leaving character leaves its party, and whoever the change concerns is told.</summary>
/// <remarks>
/// Only the session still owning the selection takes the character out: a successor that has begun keeps its party.
/// The recipients are sampled the moment the party changed, as exact sessions, from the town areas the change names.
/// </remarks>
internal sealed class PartyDepartureParticipant(IPartyService parties, ISelectedSessionDomainService sessions,
    ITownAreaDomainService townAreas) : ISessionDepartureParticipant, ISessionDepartureAction
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.Party;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(sessions.StandingOf(capture.Session) is null ? null : this);

    public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
    {
        var cleanup = parties.CleanupCharacter(context.Session.CharacterId);
        if (cleanup.Succeeded)
            context.Notify(new PartyDepartureNotice(cleanup.Notifications, Recipients(cleanup.Notifications)));
        return ValueTask.CompletedTask;
    }

    private PartyNotificationRecipientPlan Recipients(PartyNotificationPlan plan)
    {
        var characterIds = new HashSet<CharacterId>(plan.ClearAudience);
        if (plan.Snapshot is { } snapshot)
            characterIds.UnionWith(snapshot.Members.Select(member => member.CharacterId));
        if (plan.Invitation is { } invitation)
            characterIds.Add(invitation.TargetCharacterId);
        if (plan.Acceptance is { } acceptance)
        {
            characterIds.Add(acceptance.InviterCharacterId);
            characterIds.Add(acceptance.InviteeCharacterId);
        }

        var characterRecipients = characterIds
            .Select(id => sessions.TryGetInWorld(id, out var inWorld) ? inWorld : null)
            .OfType<SelectedSessionIdentity>()
            .Distinct()
            .ToArray();
        var scopes = new[] { plan.DirectoryChange?.Previous, plan.DirectoryChange?.Current }
            .OfType<PartyDirectoryScope>()
            .Distinct()
            .Select(scope => new PartyDirectoryRecipientGroup(
                scope,
                (townAreas.Find(new TownAreaKey(scope.ChannelId, scope.TownId, scope.AreaId, scope.Instance))?.Members ?? [])
                    .Select(item => item.SharesTownPresence
                        && sessions.TryGetInWorld(item.CharacterId, out var exact)
                        && item.Session == exact ? exact : null)
                    .OfType<SelectedSessionIdentity>()
                    .Distinct()
                    .ToArray()))
            .ToArray();
        return new PartyNotificationRecipientPlan(characterRecipients, scopes);
    }
}
