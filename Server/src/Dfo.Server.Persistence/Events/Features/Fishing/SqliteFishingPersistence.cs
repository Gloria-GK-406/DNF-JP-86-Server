using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteFishingPersistence(SqliteDatabase database) : IFishingPersistence
{
    public async ValueTask<FishingDay> GetAsync(AccountId account, string season, DateOnly day, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT bait_claimed, attempts, pending FROM event_fishing_day
            WHERE account_id=@account AND season_id=@season AND day=@day;
            """, p => Bind(p, account, season, day),
            r => new FishingDay(r.GetBoolean(0), r.GetInt32(1),
                r.IsDBNull(2) ? null : JsonSerializer.Deserialize<FishingCast>(r.GetString(2))), ct) ?? new();

    public async ValueTask SaveAsync(AccountId account, string season, DateOnly day, FishingDay value, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_fishing_day(account_id,season_id,day,bait_claimed,attempts,pending)
            VALUES(@account,@season,@day,@bait,@attempts,@pending)
            ON CONFLICT(account_id,season_id,day) DO UPDATE SET
                bait_claimed=excluded.bait_claimed,attempts=excluded.attempts,pending=excluded.pending;
            """, p =>
            {
                Bind(p, account, season, day);
                p.AddWithValue("@bait", value.BaitClaimed);
                p.AddWithValue("@attempts", value.Attempts);
                p.AddWithValue("@pending", value.Pending is null ? DBNull.Value : JsonSerializer.Serialize(value.Pending));
            }, ct);

    public async ValueTask<FishingNativeDay> GetNativeAsync(AccountId account, string season, DateOnly day, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT progress FROM event_fishing_native_day
            WHERE account_id=@account AND season_id=@season AND day=@day;
            """, p => Bind(p, account, season, day), r => JsonSerializer.Deserialize<FishingNativeDay>(r.GetString(0))
                ?? throw new InvalidDataException("Fishing progress JSON cannot be null."), ct) ?? new();

    public async ValueTask SaveNativeAsync(AccountId account, string season, DateOnly day, FishingNativeDay value, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_fishing_native_day(account_id,season_id,day,progress)
            VALUES(@account,@season,@day,@progress)
            ON CONFLICT(account_id,season_id,day) DO UPDATE SET progress=excluded.progress;
            """, p =>
            {
                Bind(p, account, season, day);
                p.AddWithValue("@progress", JsonSerializer.Serialize(value));
            }, ct);

    private static void Bind(SqliteParameterCollection p, AccountId account, string season, DateOnly day)
    {
        p.AddWithValue("@account", account.Value);
        p.AddWithValue("@season", season);
        p.AddWithValue("@day", day.DayNumber);
    }
}
