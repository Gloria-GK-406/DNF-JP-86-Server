using Dfo.Server.Data.Parties;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.OnlineUsers;

namespace Dfo.Server.Abstractions.Parties;

/// <summary>The sole writer and query boundary for process-local party state.</summary>
public interface IPartyService
{
    IReadOnlyList<PartySnapshot> Query(PartyDirectoryQuery query);

    PartyOperationResult CreateOrUpdateSettings(
        PartyCharacterSnapshot character,
        PartySettings settings,
        PartyTitle title);

    PartyOperationResult RequestInvite(
        PartyCharacterSnapshot inviter,
        PartyCharacterSnapshot target,
        PartyInviteDisplayState display);

    PartyOperationResult AcceptInvite(
        PartyCharacterSnapshot invitee,
        PartyCharacterSnapshot inviter);

    PartyOperationResult TransferLeadership(
        CharacterId currentLeaderCharacterId,
        CharacterId nextLeaderCharacterId);

    PartyOperationResult RemoveMember(
        CharacterId currentLeaderCharacterId,
        CharacterId targetCharacterId);

    PartyOperationResult LeaveParty(CharacterId characterId);

    /// <summary>Withdraws ordinary party state. The lease owner handles departure from a leased party.</summary>
    PartyOperationResult CleanupCharacter(CharacterId characterId);

    /// <summary>Returns a real party or a transient, one-member virtual party view.</summary>
    PartySnapshot FindParty(PartyCharacterSnapshot character);

    /// <summary>Finds current members through a stable real or virtual party identity.</summary>
    PartyMembershipSnapshot? FindByKey(PartyKey key);

    /// <summary>Returns the character's real party key, or its virtual party key outside a real party.</summary>
    PartyKey KeyOf(CharacterId characterId);
}

/// <summary>Resolves a party member's endpoint through that character's current session.</summary>
/// <remarks>
/// This is a projection query, not character-owned endpoint state. The implementation must bridge
/// character to selected session, selected session to game session, and game session to endpoint.
/// </remarks>
public interface IPartyMemberSessionEndpointSource
{
    SessionEndpoint? FindThroughCurrentSession(CharacterId characterId);
}

public enum PartyModeRuleFailure
{
    None = 0,
    UnknownCategory,
    InvalidCapacity,
    CapacityBelowMemberCount,
    InvalidModeTarget,
}

/// <summary>Default party settings and the shared rules of each party mode.</summary>
public interface IPartyModeRuleService
{
    byte MaximumCapacity { get; }

    PartySettings DefaultSettings { get; }

    decimal InitialHellInterest { get; }

    decimal AccumulateHellInterest(decimal current, decimal gain);

    decimal InitialAncientGateInterest { get; }

    decimal AccumulateAncientGateInterest(decimal current, decimal gain);

    PartySettings Normalize(PartySettings settings);

    PartyModeRuleFailure Validate(PartySettings settings, int memberCount);

    PartyModeRuleFailure ValidateAdmission(PartySettings settings, int currentMemberCount);
}

/// <summary>
/// Builds the short-lived character values rendered by native party UI.
/// </summary>
/// <remarks>
/// The values remain owned by inventory, fatigue and the selected-session runtime. This service
/// only takes an immutable display snapshot for a party command; it does not duplicate their
/// mutation or persistence rules in the party aggregate.
/// </remarks>
public interface IPartyMemberStatusDomainService
{
    ValueTask<PartyInviteDisplayState> InvitationOfAsync(
        PartyCharacterSnapshot character,
        CancellationToken cancellationToken);

    byte CurrentWeaknessOf(CharacterId characterId);
}
