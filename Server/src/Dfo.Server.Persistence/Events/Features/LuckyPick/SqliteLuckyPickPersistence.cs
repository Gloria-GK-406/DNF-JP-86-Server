using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteLuckyPickPersistence(SqliteDatabase database) : ILuckyPickPersistence
{
    public ValueTask<LuckyPickDay?> ReadDayAsync(string season, AccountId account, DateOnly day, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT logged_in,recommended_clears FROM event_lucky_pick_day
            WHERE season_id=@season AND account_id=@account AND game_day=@day;
            """, p => BindDay(p, season, account, day), r => new LuckyPickDay(r.GetBoolean(0), r.GetInt32(1)), ct);

    public async ValueTask SaveDayAsync(string season, AccountId account, DateOnly day, LuckyPickDay progress, CancellationToken ct)
    {
        await database.ExecuteAsync("""
            INSERT INTO event_lucky_pick_day(season_id,account_id,game_day,logged_in,recommended_clears)
            VALUES(@season,@account,@day,@login,@clears)
            ON CONFLICT(season_id,account_id,game_day) DO UPDATE SET
                logged_in=excluded.logged_in,recommended_clears=excluded.recommended_clears;
            """, p =>
        {
            BindDay(p, season, account, day);
            p.AddWithValue("@login", progress.LoggedIn);
            p.AddWithValue("@clears", progress.RecommendedClears);
        }, ct).ConfigureAwait(false);
    }

    private static void BindDay(SqliteParameterCollection p, string season, AccountId account, DateOnly day)
    {
        p.AddWithValue("@season", season);
        p.AddWithValue("@account", account.Value);
        p.AddWithValue("@day", day.DayNumber);
    }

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
