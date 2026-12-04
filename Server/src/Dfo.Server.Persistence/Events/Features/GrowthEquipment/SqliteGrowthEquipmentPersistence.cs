using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteGrowthEquipmentPersistence(SqliteDatabase database) : IGrowthEquipmentPersistence
{
    public async ValueTask<bool> HasProgressAsync(string season, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT 1 FROM event_growth_equipment WHERE season_id=@season LIMIT 1;",
            p => p.AddWithValue("@season", season), _ => new Marker(), ct).ConfigureAwait(false) is not null;

    public ValueTask<GrowthEquipmentProgress?> FindAsync(string season, AccountId account, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT character_id,item_uid,points,day,daily_clears,reinforced,permanent
            FROM event_growth_equipment WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account),
            r => new GrowthEquipmentProgress(new(r.GetInt32(0)), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3),
                r.GetInt32(4), r.GetBoolean(5), r.GetBoolean(6)), ct);

    public ValueTask AddAsync(string season, AccountId account, GrowthEquipmentProgress progress, CancellationToken ct) =>
        WriteAsync("""
            INSERT INTO event_growth_equipment
                (season_id,account_id,character_id,item_uid,points,day,daily_clears,reinforced,permanent)
            VALUES (@season,@account,@character,@uid,@points,@day,@clears,@reinforced,@permanent);
            """, season, account, progress, ct);

    public ValueTask UpdateAsync(string season, AccountId account, GrowthEquipmentProgress progress, CancellationToken ct) =>
        WriteAsync("""
            UPDATE event_growth_equipment SET points=@points,day=@day,daily_clears=@clears,
                reinforced=@reinforced,permanent=@permanent
            WHERE season_id=@season AND account_id=@account AND character_id=@character AND item_uid=@uid;
            """, season, account, progress, ct);

    public async ValueTask<bool> TryRecordRunAsync(int eventId, string season, AccountId account, Guid run, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_consumed_runs(event_id,season_id,account_id,run_id)
            VALUES (@event,@season,@account,@run)
            ON CONFLICT DO NOTHING;
            """, p =>
            {
                Bind(p, season, account);
                p.AddWithValue("@event", eventId);
                p.AddWithValue("@run", run.ToString("N"));
            }, ct).ConfigureAwait(false) == 1;

    private async ValueTask WriteAsync(string sql, string season, AccountId account, GrowthEquipmentProgress value, CancellationToken ct)
    {
        var changed = await database.ExecuteAsync(sql, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@character", value.Character.Value);
            p.AddWithValue("@uid", value.ItemUid);
            p.AddWithValue("@points", value.Points);
            p.AddWithValue("@day", value.Day);
            p.AddWithValue("@clears", value.DailyClears);
            p.AddWithValue("@reinforced", value.Reinforced);
            p.AddWithValue("@permanent", value.Permanent);
        }, ct).ConfigureAwait(false);
        if (changed != 1) throw new InvalidDataException("The registered growth equipment progress disappeared.");
    }

    private static void Bind(SqliteParameterCollection parameters, string season, AccountId account)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@account", account.Value);
    }

    private sealed record Marker;
}
