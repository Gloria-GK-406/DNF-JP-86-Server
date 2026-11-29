using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;

namespace Dfo.Server.Application.Guilds;

internal sealed class GuildVolunteerDomainService(
    IGuildDomainStore guilds, IGuildBenefitDomainService benefits, IGuildVolunteerStore volunteers,
    IGuildEconomySource economy, IAccountStrikerDefinitionSource definitions, ICharacterRosterDomainService rosters,
    ISkillRuleDefinitionSource skillRules,
    StrikerCharacterProjection appearances, ICharacterDomainService characters, IDungeonRunQueryDomainService runs,
    TimeProvider clock) : IGuildVolunteerDomainService
{
    public async ValueTask<GuildVolunteerPanel> ReadAsync(CharacterId viewer, CancellationToken ct)
    {
        if (await ActiveMembershipAsync(viewer, ct).ConfigureAwait(false) is not { } membership)
            return GuildVolunteerPanel.Empty;

        var roster = await guilds.ReadRosterEntriesAsync(viewer, ct).ConfigureAwait(false);
        var registrations = await volunteers.ReadRegistrationsAsync(membership.Guild.Id, ct).ConfigureAwait(false);
        var actors = new List<GuildVolunteerActor>(registrations.Count);
        foreach (var registration in registrations)
            if (await ActorAsync(roster, registration, ct).ConfigureAwait(false) is { } actor)
                actors.Add(actor);

        var leases = await volunteers.ReadLeasesAsync(membership.Guild.Id, ct).ConfigureAwait(false);
        var members = roster.Select(entry => entry.Membership.Character).ToArray();
        var byId = actors.ToDictionary(actor => actor.Member.Membership.Character);
        return new(members, actors, leases.Where(lease => members.Contains(lease.Owner)
            && byId.TryGetValue(lease.Volunteer, out var actor) && actor.AvailableSkills.Contains(lease.Skill)).ToArray());
    }

    public async ValueTask<GuildVolunteerResult> RegisterAsync(CharacterId actor, CancellationToken ct)
    {
        if (Rules() is not { } rules || await ActiveMembershipAsync(actor, ct).ConfigureAwait(false) is not { } membership)
            return new(GuildVolunteerStatus.NoEntitlement);
        var roster = await guilds.ReadRosterEntriesAsync(actor, ct).ConfigureAwait(false);
        if (await ActorAsync(roster, new(actor, rules.RegistrationRents), ct).ConfigureAwait(false) is null)
            return new(GuildVolunteerStatus.Ineligible);
        if (!await volunteers.TryRegisterAsync(membership, rules.RegistrationRents, ct).ConfigureAwait(false))
            return new(GuildVolunteerStatus.AlreadyRegistered);
        return new(GuildVolunteerStatus.Success, await ReadAsync(actor, ct).ConfigureAwait(false));
    }

    public async ValueTask<(IReadOnlyList<CharacterId> Volunteers, IReadOnlyList<CharacterId> Renters)> ReadDepartureImpactAsync(
        GuildId guild, CharacterId departing, CancellationToken ct)
    {
        var registered = (await volunteers.ReadRegistrationsAsync(guild, ct).ConfigureAwait(false))
            .Select(entry => entry.Character).ToArray();
        if (!registered.Contains(departing))
            return (registered, []);

        var leases = await volunteers.ReadLeasesAsync(guild, ct).ConfigureAwait(false);
        return (registered, leases.Where(lease => lease.Volunteer == departing).Select(lease => lease.Owner).ToArray());
    }

    public async ValueTask<GuildVolunteerResult> RemoveAsync(CharacterId actor, CharacterId? target, CancellationToken ct)
    {
        if (await ActiveMembershipAsync(actor, ct).ConfigureAwait(false) is not { } membership)
            return new(GuildVolunteerStatus.NoEntitlement);
        var volunteer = target ?? actor;
        if (volunteer != actor && !membership.Member.IsLeader)
            return new(GuildVolunteerStatus.Unavailable);
        var leases = await volunteers.ReadLeasesAsync(membership.Guild.Id, ct).ConfigureAwait(false);
        if (!await volunteers.RemoveAsync(membership.Guild.Id, volunteer, ct).ConfigureAwait(false))
            return new(GuildVolunteerStatus.Unavailable);
        return new(GuildVolunteerStatus.Success, await ReadAsync(actor, ct).ConfigureAwait(false), Removed: volunteer,
            InvalidatedRenters: leases.Where(lease => lease.Volunteer == volunteer).Select(lease => lease.Owner).ToArray());
    }

    public async ValueTask<GuildVolunteerResult> RentAsync(CharacterId buyer, CharacterId volunteer, ushort skill,
        CancellationToken ct)
    {
        if (Rules() is not { } rules || await ActiveMembershipAsync(buyer, ct).ConfigureAwait(false) is not { } membership)
            return new(GuildVolunteerStatus.NoEntitlement);
        var panel = await ReadAsync(buyer, ct).ConfigureAwait(false);
        var actor = panel.Actors.SingleOrDefault(candidate => candidate.Member.Membership.Character == volunteer);
        if (buyer == volunteer || actor is null || !actor.AvailableSkills.Contains(skill)
            || !rules.Prices.TryGetValue(actor.Member.Level, out var price))
            return new(GuildVolunteerStatus.Ineligible);

        var oldLease = panel.Leases.SingleOrDefault(lease => lease.Owner == buyer);
        if (oldLease is { RemainingUses: > 0 } && oldLease.Volunteer == volunteer && oldLease.Skill == skill)
            return new(GuildVolunteerStatus.Success, panel, actor, oldLease);
        if (actor.RemainingRents == 0)
            return new(GuildVolunteerStatus.Unavailable);
        var remaining = price.BuyerGold == 0
            ? await characters.Get(buyer).GoldAsync(ct).ConfigureAwait(false)
            : await characters.Get(buyer).TrySpendGoldAsync(price.BuyerGold, ct).ConfigureAwait(false);
        if (remaining is null)
            return new(GuildVolunteerStatus.InsufficientGold);
        if (!await volunteers.TryTakeRentAsync(membership.Guild.Id, volunteer, ct).ConfigureAwait(false))
            throw new InvalidOperationException("Volunteer rental availability changed in its write transaction.");

        await volunteers.SaveLeaseAsync(membership.Member, volunteer, skill, rules.RentalUses, ct).ConfigureAwait(false);
        var sellerGold = price.SellerGold == 0 ? (int?)null
            : await characters.Get(volunteer).AddGoldAsync(price.SellerGold, ct).ConfigureAwait(false);
        var updated = await ReadAsync(buyer, ct).ConfigureAwait(false);
        return new(GuildVolunteerStatus.Success, updated,
            updated.Actors.Single(candidate => candidate.Member.Membership.Character == volunteer),
            updated.Leases.Single(lease => lease.Owner == buyer), BuyerGold: remaining, SellerGold: sellerGold);
    }

    public async ValueTask<GuildVolunteerResult> CancelAsync(CharacterId buyer, CancellationToken ct)
    {
        if (await ActiveMembershipAsync(buyer, ct).ConfigureAwait(false) is null)
            return new(GuildVolunteerStatus.NoEntitlement);
        await volunteers.CancelLeaseAsync(buyer, ct).ConfigureAwait(false);
        return new(GuildVolunteerStatus.Success, await ReadAsync(buyer, ct).ConfigureAwait(false));
    }

    public async ValueTask<GuildVolunteerResult> UseAsync(CharacterId buyer, DungeonRunState expected, CancellationToken ct)
    {
        var current = runs.Find(buyer);
        if (Rules() is not { } rules || current is null || !AllowsUse(current, expected, buyer, rules))
            return new(GuildVolunteerStatus.Unavailable);

        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        if (await ActiveMembershipAsync(buyer, ct).ConfigureAwait(false) is not { } member
            || await volunteers.FindLeaseAsync(buyer, member.Guild.Id, ct).ConfigureAwait(false) is not { RemainingUses: > 0 } lease
            || lease.NextUseAt > now
            || await ActiveSkillsAsync(lease.Volunteer, ct).ConfigureAwait(false) is not { } skills
            || !skills.Available.Contains(lease.Skill)
            || runs.Find(buyer) is not { } latest || !AllowsUse(latest, expected, buyer, rules))
            return new(GuildVolunteerStatus.Unavailable);
        return await volunteers.TryConsumeUseAsync(lease, now, checked(now + (long)rules.Cooldown.TotalMilliseconds), ct)
            .ConfigureAwait(false)
            ? new(GuildVolunteerStatus.Success, RemainingUses: checked((byte)(lease.RemainingUses - 1)))
            : new(GuildVolunteerStatus.Unavailable);
    }

    private static bool AllowsUse(DungeonRunState current, DungeonRunState expected, CharacterId buyer, GuildVolunteerRules rules) =>
        current.RunId == expected.RunId && current.RoomVersion == expected.RoomVersion
        && current.Layout.Mode.Kind == DungeonRunKind.Ordinary && !current.Layout.IsPractice
        && !current.IsSettled && !current.DeadParticipants.Contains(buyer)
        && current.ReadyParticipants.Contains(buyer)
        && !rules.ForbiddenDungeons.Contains(current.Layout.DungeonId)
        && !rules.ForbiddenMaps.Contains(current.CurrentRoomMapId);

    private GuildVolunteerRules? Rules() => economy.ReadContentCatalog()?.Volunteers;

    private async ValueTask<GuildMembership?> ActiveMembershipAsync(CharacterId viewer, CancellationToken ct)
    {
        var member = await guilds.FindMembershipAsync(viewer, ct).ConfigureAwait(false);
        return member is not null && (await benefits.ReadContentsAsync(member.Guild.Id, ct).ConfigureAwait(false))
            .Any(content => content.Kind == GuildContentKind.Volunteer) ? member : null;
    }

    private async ValueTask<GuildVolunteerActor?> ActorAsync(IReadOnlyList<GuildRosterEntry> roster,
        GuildVolunteerRegistration registration, CancellationToken ct)
    {
        if (roster.SingleOrDefault(member => member.Membership.Character == registration.Character) is not { } member)
            return null;
        var definition = definitions.Load();
        if (await ActiveSkillsAsync(member, definition, ct).ConfigureAwait(false) is not { } skills)
            return null;
        var account = await rosters.GetAccountRosterAsync(member.Account, ct).ConfigureAwait(false);
        if (account.Characters.SingleOrDefault(candidate => candidate.CharacterId == registration.Character) is not { } candidate)
            return null;
        return new(member, registration.RemainingRents,
            await appearances.BuildAsync(member.Account, candidate, skills.Page,
                definition.DefaultAvatars.GetValueOrDefault((skills.Career.Job, skills.Career.GrowType)) ?? [], clock.GetUtcNow(), ct)
                .ConfigureAwait(false), skills.Available);
    }

    private async ValueTask<VolunteerSkills?> ActiveSkillsAsync(CharacterId volunteer, CancellationToken ct)
    {
        var roster = await guilds.ReadRosterEntriesAsync(volunteer, ct).ConfigureAwait(false);
        return roster.FirstOrDefault(row => row.Membership.Character == volunteer) is { } member
            ? await ActiveSkillsAsync(member, definitions.Load(), ct).ConfigureAwait(false)
            : null;
    }

    private async ValueTask<VolunteerSkills?> ActiveSkillsAsync(GuildRosterEntry member, AccountStrikerDefinition definition,
        CancellationToken ct)
    {
        var career = CharacterCareer.FromPacked(checked((byte)member.Job), member.GrowType);
        if (member.Level < definition.MinimumLevel || career.Awakening == 0)
            return null;
        var page = await appearances.ReadActivePageAsync(member.Membership.Character, ct).ConfigureAwait(false);
        var active = new CharacterSkillPageState(page?.PageIndex ?? 0, page?.Skills
            .Where(skill => skill.Slot is >= 0 and <= byte.MaxValue && skill.SkillId is > 0 and <= ushort.MaxValue)
            .OrderBy(skill => skill.Slot).Take(byte.MaxValue).ToArray() ?? []);
        var rules = skillRules.Get(career.Job).Skills;
        var available = definition.SkillScripts.Keys
            .Where(key => key.Job == career.Job && key.GrowType == career.GrowType
                && rules.TryGetValue(key.Skill, out var rule) && rule.RequiredLevel <= member.Level)
            .Select(key => checked((ushort)key.Skill)).Order().ToArray();
        return new(career, active, available);
    }

    private sealed record VolunteerSkills(CharacterCareer Career, CharacterSkillPageState Page, IReadOnlyList<ushort> Available);
}
