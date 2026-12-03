using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteLuckyPickPersistence(SqliteDatabase database) : ILuckyPickPersistence
{
    public ValueTask<IReadOnlyList<LuckyPickDrawRecord>> ReadAsync(
        string season, AccountId account, DateOnly week, CancellationToken ct) =>
        database.ReadAllAsync("""
            SELECT cell_key,item_id,game_day,ordinal,misses_after
            FROM event_lucky_pick_draws
            WHERE season_id=@season AND account_id=@account AND week_start=@week
            ORDER BY ordinal;
            """, p => Bind(p, season, account, week), r =>
            new LuckyPickDrawRecord(new(checked((ushort)r.GetInt32(0)), r.GetInt32(1)),
                DateOnly.FromDayNumber(r.GetInt32(2)), r.GetInt32(3), r.GetInt32(4)), ct);

    public async ValueTask InsertAsync(
        string season, AccountId account, DateOnly week, LuckyPickDrawRecord draw, CancellationToken ct)
    {
        await database.ExecuteAsync("""
            INSERT INTO event_lucky_pick_draws(season_id,account_id,week_start,cell_key,item_id,game_day,ordinal,misses_after)
            VALUES(@season,@account,@week,@cell,@item,@day,@ordinal,@misses);
            """, p =>
        {
            Bind(p, season, account, week);
            p.AddWithValue("@cell", (int)draw.Cell.Key);
            p.AddWithValue("@item", draw.Cell.ItemId);
            p.AddWithValue("@day", draw.Day.DayNumber);
            p.AddWithValue("@ordinal", draw.Ordinal);
            p.AddWithValue("@misses", draw.MissesAfter);
        }, ct).ConfigureAwait(false);
    }

    private static void Bind(SqliteParameterCollection parameters, string season, AccountId account, DateOnly week)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@week", week.DayNumber);
    }
}
