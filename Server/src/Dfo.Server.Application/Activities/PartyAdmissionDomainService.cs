using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Activities;

/// <summary>The party commands' activity admission (spec-005 Q1, Q3 to Q8), answered from the one admission table.</summary>
/// <remarks>
/// The sessions asked are the commands' own: the caller found by its connection, the other side and the online
/// members found in the world. Each is its account's current selection, so the admission reads the same owners by
/// the same character keys the commands read before.
/// </remarks>
internal sealed class PartyAdmissionDomainService(ICharacterActivityAdmission admission) : IPartyAdmissionDomainService
{
    public CharacterActivity? SeatConflict(SelectedSessionIdentity first, SelectedSessionIdentity second) =>
        EitherSide(ActivityAdmission.PartyDuelSeat, first, second);

    public CharacterActivity? RaidRecruitmentConflict(SelectedSessionIdentity session) =>
        admission.Conflict(ActivityAdmission.PartyRaidRecruitment, session);

    public CharacterActivity? RunConflict(SelectedSessionIdentity first, SelectedSessionIdentity second) =>
        EitherSide(ActivityAdmission.PartyRun, first, second);

    public CharacterActivity? RemovalConflict(IReadOnlyList<SelectedSessionIdentity> candidates)
    {
        foreach (var candidate in candidates)
            if (admission.Conflict(ActivityAdmission.PartyMemberRemoval, candidate) is { } conflict)
                return conflict;
        return null;
    }

    private CharacterActivity? EitherSide(ActivityAdmission action, SelectedSessionIdentity first, SelectedSessionIdentity second) =>
        admission.Conflict(action, first) ?? admission.Conflict(action, second);
}
