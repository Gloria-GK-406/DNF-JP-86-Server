using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Guilds;

public sealed record GuildVolunteerRegistration(CharacterId Character, byte RemainingRents);
public sealed record GuildVolunteerLease(CharacterId Owner, CharacterId Volunteer, ushort Skill, byte RemainingUses,
    long NextUseAt);
public sealed record GuildVolunteerActor(GuildRosterEntry Member, byte RemainingRents,
    AccountSupportCharacterEntryState Appearance, IReadOnlyList<ushort> AvailableSkills);
public sealed record GuildVolunteerPanel(IReadOnlyList<CharacterId> Members, IReadOnlyList<GuildVolunteerActor> Actors,
    IReadOnlyList<GuildVolunteerLease> Leases)
{
    public static GuildVolunteerPanel Empty { get; } = new([], [], []);
}

public enum GuildVolunteerStatus { Success, Unavailable, AlreadyRegistered, NoEntitlement, Ineligible, InsufficientGold }

public sealed record GuildVolunteerResult(GuildVolunteerStatus Status, GuildVolunteerPanel? Panel = null,
    GuildVolunteerActor? Actor = null, GuildVolunteerLease? Lease = null,
    CharacterId? Removed = null, int? BuyerGold = null, int? SellerGold = null, byte? RemainingUses = null,
    IReadOnlyList<CharacterId>? InvalidatedRenters = null);

public interface IGuildVolunteerDomainService
{
    ValueTask<GuildVolunteerPanel> ReadAsync(CharacterId viewer, CancellationToken ct);
    ValueTask<(IReadOnlyList<CharacterId> Volunteers, IReadOnlyList<CharacterId> Renters)> ReadDepartureImpactAsync(
        GuildId guild, CharacterId departing, CancellationToken ct);
    ValueTask<GuildVolunteerResult> RegisterAsync(CharacterId actor, CancellationToken ct);
    ValueTask<GuildVolunteerResult> RemoveAsync(CharacterId actor, CharacterId? target, CancellationToken ct);
    ValueTask<GuildVolunteerResult> RentAsync(CharacterId buyer, CharacterId volunteer, ushort skill, CancellationToken ct);
    ValueTask<GuildVolunteerResult> CancelAsync(CharacterId buyer, CancellationToken ct);
    ValueTask<GuildVolunteerResult> UseAsync(CharacterId buyer, DungeonRunState expected, CancellationToken ct);

    /// <summary>
    /// The activity that refuses registering, removing, renting or cancelling a volunteer for the session; null when
    /// none does. Any dungeon participation refuses them (admission row Q12); using a rental needs a run instead.
    /// </summary>
    CharacterActivity? ChangeConflict(SelectedSessionIdentity actor);
}

public interface IGuildVolunteerStore
{
    ValueTask<IReadOnlyList<GuildVolunteerRegistration>> ReadRegistrationsAsync(GuildId guild, CancellationToken ct);
    ValueTask<IReadOnlyList<GuildVolunteerLease>> ReadLeasesAsync(GuildId guild, CancellationToken ct);
    ValueTask<GuildVolunteerLease?> FindLeaseAsync(CharacterId owner, GuildId guild, CancellationToken ct);
    ValueTask<bool> TryRegisterAsync(GuildMembership member, byte rents, CancellationToken ct);
    ValueTask<bool> RemoveAsync(GuildId guild, CharacterId volunteer, CancellationToken ct);
    ValueTask<bool> TryTakeRentAsync(GuildId guild, CharacterId volunteer, CancellationToken ct);
    ValueTask SaveLeaseAsync(GuildMember buyer, CharacterId volunteer, ushort skill, byte uses, CancellationToken ct);
    ValueTask CancelLeaseAsync(CharacterId buyer, CancellationToken ct);
    ValueTask<bool> TryConsumeUseAsync(GuildVolunteerLease lease, long now, long nextUse, CancellationToken ct);
}
