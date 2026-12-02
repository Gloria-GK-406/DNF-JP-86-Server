using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Marriage;

/// <summary>Read-only facts about the people in a marriage: sessions, town, level, pairing and gold.</summary>
internal sealed class MarriageEligibility(ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService onlineCharacters,
    ICharacterDomainService characters, IMarriageProposalRuleService proposalRules, ICharacterInventoryEntryDomainService inventory,
    IMarriageChurchRuleService churchRules, ISameChannelDomainService channels)
{
    /// <remarks>The use cases reach the session only through here (<c>MarriageArchitectureTests</c>).</remarks>
    public bool IsCurrent(SelectedSessionIdentity session) => sessions.IsInWorld(session);

    public SelectedSessionIdentity? InWorldSessionOf(CharacterId character) =>
        sessions.TryGetInWorld(character, out var session) ? session : null;

    public bool SameTown(SelectedSessionIdentity first, SelectedSessionIdentity second) =>
        channels.AreOnSameChannel(first, second) && onlineCharacters.StandingOf(first) is { SharesTownPresence: true } a
        && onlineCharacters.StandingOf(second) is { SharesTownPresence: true } b && a.Area == b.Area;

    public async ValueTask<bool> AtWeddingPriestAsync(SelectedSessionIdentity actor, CancellationToken ct) =>
        onlineCharacters.StandingOf(actor) is { SharesTownPresence: true } standing
        && await churchRules.IsWeddingPriestAreaAsync(standing.Area.TownId, standing.Area.AreaId, ct).ConfigureAwait(false);

    /// <summary>Both meet the minimum level and their jobs form an opposite-sex pair.</summary>
    public async ValueTask<bool> CanPairAsync(SelectedSessionIdentity firstSession, SelectedSessionIdentity secondSession, CancellationToken ct)
    {
        var first = await characters.Get(firstSession.CharacterId).IdentityAsync(ct).ConfigureAwait(false);
        var second = await characters.Get(secondSession.CharacterId).IdentityAsync(ct).ConfigureAwait(false);
        var a = await characters.Get(firstSession.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        var b = await characters.Get(secondSession.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        return first is not null && second is not null && a is not null && b is not null
            && a.Level >= proposalRules.MinimumLevel && b.Level >= proposalRules.MinimumLevel && proposalRules.CanPair(first.Job, second.Job);
    }

    public async ValueTask<bool> CanAffordAsync(CharacterId character, int gold, CancellationToken ct) =>
        await characters.Get(character).GoldAsync(ct).ConfigureAwait(false) >= gold;

    /// <summary>The partner as 03F3 shows them; null when the character cannot be read.</summary>
    public async ValueTask<MarriagePartnerProfile?> ProfileAsync(SelectedSessionIdentity peer, CancellationToken ct)
    {
        var domain = characters.Get(peer.CharacterId);
        var identity = await domain.IdentityAsync(ct).ConfigureAwait(false);
        var progress = await domain.ProgressAsync(ct).ConfigureAwait(false);
        if (identity is null || progress is null) return null;
        var current = await inventory.ReadCurrentAsync(peer.AccountId, peer.CharacterId, ct).ConfigureAwait(false);
        var worn = current.Containers.SingleOrDefault(x => x.ContainerType == InventoryContainerType.Equipment)?.Items ?? [];
        var equipment = Enumerable.Range(0, 13).Select(slot => worn.SingleOrDefault(x => x.SlotIndex == slot)?.Core.ItemId ?? 0).ToArray();
        return new(peer.CharacterId.Value, identity.Name, identity.Job, progress.Level, identity.GrowType, equipment);
    }
}
