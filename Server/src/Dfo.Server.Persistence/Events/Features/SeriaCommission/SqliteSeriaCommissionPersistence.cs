using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteSeriaCommissionPersistence(SqliteDatabase database) : ISeriaCommissionPersistence
{
    public ValueTask<SeriaCommissionProgress?> FindAsync(string season, AccountId account, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT character_id, deadline_ms, completion_item_id, clears, expiry_acknowledged
            FROM seria_commission WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account),
            r => new SeriaCommissionProgress(new(r.GetInt32(0)), DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(1)),
                r.GetInt32(2), r.GetByte(3), r.GetBoolean(4)), ct);

    public ValueTask<bool> HasDrawnAsync(string season, AccountId account, DateOnly day, CancellationToken ct) =>
        database.ReadAsync(async (command, token) =>
        {
            command.CommandText = """
                SELECT EXISTS (SELECT 1 FROM seria_commission_draw
                    WHERE season_id=@season AND account_id=@account AND game_day>=@day);
                """;
            BindDay(command.Parameters, season, account, day);
            return await command.ExecuteScalarAsync(token).ConfigureAwait(false) is 1L;
        }, ct);

    public async ValueTask<bool> TryRecordDrawAsync(string season, AccountId account, DateOnly day, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO seria_commission_draw(season_id,account_id,game_day)
            VALUES(@season,@account,@day)
            ON CONFLICT(season_id,account_id) DO UPDATE SET game_day=excluded.game_day
            WHERE seria_commission_draw.game_day<excluded.game_day;
            """, p => BindDay(p, season, account, day), ct).ConfigureAwait(false) == 1;

    public async ValueTask<bool> TryStartAsync(string season, AccountId account, SeriaCommissionProgress progress, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO seria_commission(season_id,account_id,character_id,deadline_ms,completion_item_id,clears,expiry_acknowledged)
            VALUES(@season,@account,@character,@deadline,@item,0,0) ON CONFLICT DO NOTHING;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@character", progress.Character.Value);
            p.AddWithValue("@deadline", progress.Deadline.ToUnixTimeMilliseconds());
            p.AddWithValue("@item", progress.CompletionItemId);
        }, ct).ConfigureAwait(false) == 1;

    public async ValueTask<bool> CountClearAsync(string season, AccountId account, Guid run, int maximum, CancellationToken ct)
    {
        var inserted = await database.ExecuteAsync("""
            INSERT INTO seria_commission_clear(season_id,account_id,run_id)
            VALUES(@season,@account,@run) ON CONFLICT DO NOTHING;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@run", run.ToString("N"));
        }, ct).ConfigureAwait(false);
        if (inserted == 0) return false;

        return await database.ExecuteAsync("""
            UPDATE seria_commission SET clears=clears+1
            WHERE season_id=@season AND account_id=@account AND clears<@maximum;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@maximum", maximum);
        }, ct).ConfigureAwait(false) == 1;
    }

    public async ValueTask AcknowledgeExpiryAsync(string season, AccountId account, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            UPDATE seria_commission SET expiry_acknowledged=1 WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account), ct).ConfigureAwait(false);

    private static void Bind(SqliteParameterCollection parameters, string season, AccountId account)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@account", account.Value);
    }

    private static void BindDay(SqliteParameterCollection parameters, string season, AccountId account, DateOnly day)
    {
        Bind(parameters, season, account);
        parameters.AddWithValue("@day", day.DayNumber);
    }
}
