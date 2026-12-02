using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Activities;

/// <summary>Which activities refuse a party request, answer or change; the party side of the activity admission.</summary>
/// <remarks>
/// <para>
/// Each method asks one admission row and answers the first conflict, or null; how a conflict is refused, and where
/// in the command it is asked, stays with the party commands, which ask these in the order and at the steps they
/// always have. Sides and candidates are asked in the order given and none after the first conflict.
/// </para>
/// <para>
/// A service of its own rather than part of <c>IPartyService</c>: the seat, raid recruitment and run owners these rows
/// read all depend on the party service, so it cannot ask them, and the party contracts carry no session identity.
/// Nothing may depend on this one in turn.
/// </para>
/// </remarks>
public interface IPartyAdmissionDomainService
{
    /// <summary>The duel seat, practice rooms included, that refuses a party request or answer; either side.</summary>
    CharacterActivity? SeatConflict(SelectedSessionIdentity first, SelectedSessionIdentity second);

    /// <summary>The raid recruitment that turns a party request, answer or change over to the raid's own squads.</summary>
    /// <remarks>A held place is not a recruitment. Which raid squad step follows is the raid's own dispatch.</remarks>
    CharacterActivity? RaidRecruitmentConflict(SelectedSessionIdentity session);

    /// <summary>The dungeon run that refuses a party request or answer; either side.</summary>
    /// <remarks>
    /// A run's members are its party's current members who entered it, so growing that party would hand a character
    /// outside the entry roster a place beside the run: an invite or an application into a running party is refused,
    /// and so is a run member (alone in a virtual party too) joining elsewhere. Both commands already require both
    /// sides to stand in town and entering a run leaves it, so this is unreachable today; the commands refuse it as
    /// they refuse a side outside town.
    /// </remarks>
    CharacterActivity? RunConflict(SelectedSessionIdentity first, SelectedSessionIdentity second);

    /// <summary>The dungeon participation that refuses removing a party member; any candidate.</summary>
    CharacterActivity? RemovalConflict(IReadOnlyList<SelectedSessionIdentity> candidates);
}
