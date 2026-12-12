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
            SELECT progress FROM event_fishing_native_day
            WHERE account_id=@account AND season_id=@season AND day=@day;
            """, p => Bind(p, account, season, day), r => JsonSerializer.Deserialize<FishingDay>(r.GetString(0))
                ?? throw new InvalidDataException("Fishing progress JSON cannot be null."), ct) ?? new();

    public async ValueTask SaveAsync(AccountId account, string season, DateOnly day, FishingDay value, CancellationToken ct) =>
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
