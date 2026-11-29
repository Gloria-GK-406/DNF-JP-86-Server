using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Guilds;

internal sealed class SqliteGuildVolunteerStore(SqliteDatabase database) : IGuildVolunteerStore
{
    public ValueTask<IReadOnlyList<GuildVolunteerRegistration>> ReadRegistrationsAsync(GuildId guild, CancellationToken ct) =>
        database.ReadAllAsync("""
            SELECT character_id,remaining_rents FROM guild_volunteers
            WHERE guild_id=@guild ORDER BY character_id
            """, p => BindGuild(p, guild), r => new GuildVolunteerRegistration(
                new(r.GetInt32(0)), checked((byte)r.GetInt32(1))), ct);

    public ValueTask<IReadOnlyList<GuildVolunteerLease>> ReadLeasesAsync(GuildId guild, CancellationToken ct) =>
        database.ReadAllAsync("""
            SELECT r.owner_id,r.volunteer_id,r.skill_id,r.remaining_uses,r.next_use_at
            FROM guild_volunteer_rentals r JOIN guild_volunteers v ON v.character_id=r.volunteer_id
            WHERE v.guild_id=@guild ORDER BY r.owner_id
            """, p => BindGuild(p, guild), ReadLease, ct);

    public ValueTask<GuildVolunteerLease?> FindLeaseAsync(CharacterId owner, GuildId guild, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT r.owner_id,r.volunteer_id,r.skill_id,r.remaining_uses,r.next_use_at
            FROM guild_volunteer_rentals r JOIN guild_volunteers v ON v.character_id=r.volunteer_id
            WHERE v.guild_id=@guild AND r.owner_id=@owner
            """, p =>
            {
                BindGuild(p, guild);
                p.AddWithValue("@owner", owner.Value);
            }, ReadLease, ct);

    public async ValueTask<bool> TryRegisterAsync(GuildMembership membership, byte rents, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO guild_volunteers(character_id,membership_id,guild_id,remaining_rents)
            VALUES(@character,@membership,@guild,@rents) ON CONFLICT(character_id) DO NOTHING
            """, p =>
            {
                BindGuild(p, membership.Guild.Id);
                p.AddWithValue("@character", membership.Member.Character.Value);
                p.AddWithValue("@membership", membership.Member.MembershipId);
                p.AddWithValue("@rents", (int)rents);
            }, ct).ConfigureAwait(false) == 1;

    public async ValueTask<bool> RemoveAsync(GuildId guild, CharacterId volunteer, CancellationToken ct) =>
        await database.ExecuteAsync("""
            DELETE FROM guild_volunteers WHERE guild_id=@guild AND character_id=@character
            """, p => BindRegistration(p, guild, volunteer), ct).ConfigureAwait(false) == 1;

    public async ValueTask<bool> TryTakeRentAsync(GuildId guild, CharacterId volunteer, CancellationToken ct) =>
        await database.ExecuteAsync("""
            UPDATE guild_volunteers SET remaining_rents=remaining_rents-1
            WHERE guild_id=@guild AND character_id=@character AND remaining_rents>0
            """, p => BindRegistration(p, guild, volunteer), ct).ConfigureAwait(false) == 1;

    public async ValueTask SaveLeaseAsync(GuildMember buyer, CharacterId volunteer, ushort skill, byte uses,
        CancellationToken ct)
    {
        await database.ExecuteAsync("""
            INSERT INTO guild_volunteer_rentals(owner_id,membership_id,volunteer_id,skill_id,remaining_uses)
            VALUES(@owner,@membership,@volunteer,@skill,@uses)
            ON CONFLICT(owner_id) DO UPDATE SET volunteer_id=excluded.volunteer_id,
                skill_id=excluded.skill_id,remaining_uses=excluded.remaining_uses
            """, p =>
            {
                p.AddWithValue("@owner", buyer.Character.Value);
                p.AddWithValue("@membership", buyer.MembershipId);
                p.AddWithValue("@volunteer", volunteer.Value);
                p.AddWithValue("@skill", (int)skill);
                p.AddWithValue("@uses", (int)uses);
            }, ct).ConfigureAwait(false);
    }

    public async ValueTask CancelLeaseAsync(CharacterId buyer, CancellationToken ct)
    {
        await database.ExecuteAsync("DELETE FROM guild_volunteer_rentals WHERE owner_id=@owner",
            p => p.AddWithValue("@owner", buyer.Value), ct).ConfigureAwait(false);
    }

    public async ValueTask<bool> TryConsumeUseAsync(GuildVolunteerLease lease, long now, long nextUse, CancellationToken ct) =>
        await database.ExecuteAsync("""
            UPDATE guild_volunteer_rentals SET remaining_uses=remaining_uses-1,next_use_at=@next
            WHERE owner_id=@owner AND volunteer_id=@volunteer AND skill_id=@skill
              AND remaining_uses=@uses AND remaining_uses>0 AND next_use_at<=@now
            """, p =>
            {
                p.AddWithValue("@owner", lease.Owner.Value);
                p.AddWithValue("@volunteer", lease.Volunteer.Value);
                p.AddWithValue("@skill", (int)lease.Skill);
                p.AddWithValue("@uses", (int)lease.RemainingUses);
                p.AddWithValue("@now", now);
                p.AddWithValue("@next", nextUse);
            }, ct).ConfigureAwait(false) == 1;

    private static void BindGuild(SqliteParameterCollection p, GuildId guild) =>
        p.AddWithValue("@guild", (long)guild.Value);

    private static GuildVolunteerLease ReadLease(SqliteDataReader r) =>
        new(new(r.GetInt32(0)), new(r.GetInt32(1)), checked((ushort)r.GetInt32(2)), checked((byte)r.GetInt32(3)), r.GetInt64(4));

    private static void BindRegistration(SqliteParameterCollection p, GuildId guild, CharacterId character)
    {
        BindGuild(p, guild);
        p.AddWithValue("@character", character.Value);
    }
}
