using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqlitePcRoomTimePointPersistence(SqliteDatabase database) : IPcRoomTimePointPersistence
{
    // Game days are represented by their UTC start in milliseconds. Day -1 holds the season's claim bits.
    public async ValueTask<PcRoomTimePointProgress> ProgressAsync(string season, AccountId account, long day,
        int maximum, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT COALESCE(MAX(CASE WHEN day_start=@day THEN online_ms END),0),
                   COALESCE(MAX(CASE WHEN day_start=@day THEN claimed END),0),
                   COUNT(CASE WHEN day_start<=@day AND online_ms>=@maximum THEN 1 END),
                   COALESCE(MAX(CASE WHEN day_start=-1 THEN claimed END),0),
                   COALESCE(MAX(credited_until),0)
            FROM event_pcroom_timepoint WHERE season_id=@season AND account_id=@account;
            """, p => { Bind(p, season, account, day); p.AddWithValue("@maximum", maximum); },
            r => new PcRoomTimePointProgress(r.GetInt64(0), checked((byte)r.GetInt32(1)),
                checked((uint)r.GetInt64(2)), checked((byte)r.GetInt32(3)), r.GetInt64(4)), ct))!;

    public async ValueTask AccrueAsync(string season, AccountId account, long day, long from, long until, int maximum,
        CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_pcroom_timepoint(season_id,account_id,day_start,online_ms,credited_until)
            VALUES(@season,@account,@day,MIN(@maximum,@until-@from),@until)
            ON CONFLICT(season_id,account_id,day_start) DO UPDATE SET
                online_ms=MIN(@maximum,online_ms+@until-MAX(credited_until,@from)), credited_until=@until
            WHERE credited_until<@until AND online_ms<@maximum;
            """, p =>
            {
                Bind(p, season, account, day);
                p.AddWithValue("@from", from);
                p.AddWithValue("@until", until);
                p.AddWithValue("@maximum", maximum);
            }, ct);

    public async ValueTask<bool> MarkClaimedAsync(string season, AccountId account, long day, int bit,
        bool period, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_pcroom_timepoint(season_id,account_id,day_start,claimed) VALUES(@season,@account,@day,@bit)
            ON CONFLICT(season_id,account_id,day_start) DO UPDATE SET claimed=claimed|@bit
            WHERE (claimed & @bit)=0;
            """, p => { Bind(p, season, account, period ? -1 : day); p.AddWithValue("@bit", bit); }, ct) == 1;

    public async ValueTask<bool> HasProgressAsync(string season, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT 1 FROM event_pcroom_timepoint WHERE season_id=@season LIMIT 1;",
            p => p.AddWithValue("@season", season), _ => new object(), ct) is not null;

    private static void Bind(SqliteParameterCollection p, string season, AccountId account, long day)
    {
        p.AddWithValue("@season", season);
        p.AddWithValue("@account", account.Value);
        p.AddWithValue("@day", day);
    }
}
