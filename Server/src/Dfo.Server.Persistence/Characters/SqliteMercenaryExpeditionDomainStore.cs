using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Characters;

internal sealed class SqliteMercenaryExpeditionDomainStore(SqliteDatabase database) : IMercenaryExpeditionDomainStore
{
    public ValueTask<IReadOnlyList<MercenaryAssignment>> ReadAsync(AccountId account, CancellationToken ct) =>
        database.ReadAllAsync("""
            SELECT m.character_id,m.level,m.area,m.period,m.started_at,m.ends_at,m.base_seconds,m.multiplier
            FROM character_mercenary_expeditions m JOIN characters c ON c.character_id=m.character_id
            WHERE c.account_id=@account AND c.delete_flag=0 AND m.account_id=@account
            """, p => p.AddWithValue("@account", account.Value),
            r => new MercenaryAssignment(r.GetInt32(0), r.GetInt32(1), r.GetByte(2), r.GetByte(3),
                r.GetInt64(4), r.GetInt64(5), r.GetInt32(6), r.GetDouble(7)), ct);

    public async ValueTask<bool> TryInsertAsync(AccountId account, MercenaryAssignment value, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO character_mercenary_expeditions
                (character_id,account_id,level,area,period,started_at,ends_at,base_seconds,multiplier)
            SELECT character_id,account_id,@level,@area,@period,@start,@end,@unit,@multiplier FROM characters
            WHERE character_id=@character AND account_id=@account AND delete_flag=0
            ON CONFLICT(character_id) DO NOTHING
            """, p =>
            {
                p.AddWithValue("@account", account.Value);
                p.AddWithValue("@character", value.CharacterId);
                p.AddWithValue("@level", value.Level);
                p.AddWithValue("@area", value.Area);
                p.AddWithValue("@period", value.Period);
                p.AddWithValue("@start", value.StartedAt);
                p.AddWithValue("@end", value.EndsAt);
                p.AddWithValue("@unit", value.BaseSeconds);
                p.AddWithValue("@multiplier", value.Multiplier);
            }, ct).ConfigureAwait(false) == 1;

    public async ValueTask<bool> TryRemoveAsync(AccountId account, MercenaryAssignment value, CancellationToken ct) =>
        await database.ExecuteAsync("""
            DELETE FROM character_mercenary_expeditions
            WHERE character_id=@character AND account_id=@account AND started_at=@start AND ends_at=@end
            """, p =>
            {
                p.AddWithValue("@account", account.Value);
                p.AddWithValue("@character", value.CharacterId);
                p.AddWithValue("@start", value.StartedAt);
                p.AddWithValue("@end", value.EndsAt);
            }, ct).ConfigureAwait(false) == 1;
}
