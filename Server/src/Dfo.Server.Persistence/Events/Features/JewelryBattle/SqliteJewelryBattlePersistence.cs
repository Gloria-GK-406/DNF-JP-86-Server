using System.Text.Json;
using System.Globalization;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteJewelryBattlePersistence(SqliteDatabase database) : IJewelryBattlePersistence
{
    public ValueTask<JewelryBattleProgress?> ReadAsync(AccountId account, string season, CancellationToken ct) =>
        database.ReadFirstAsync("SELECT progress FROM event_jewelry_battle WHERE account_id=@account AND season_id=@season;",
            parameters => Bind(parameters, account, season), reader => JsonSerializer.Deserialize<JewelryBattleProgress>(reader.GetString(0))
                ?? throw new InvalidDataException("Jewelry battle progress is missing."), ct);

    public async ValueTask<bool> HasReceivedDailyTicketAsync(AccountId account, DateOnly day, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT season_id FROM event_jewelry_battle
            WHERE account_id=@account AND json_extract(progress, '$.TicketDay')=@day LIMIT 1;
            """, parameters =>
        {
            parameters.AddWithValue("@account", account.Value);
            parameters.AddWithValue("@day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }, reader => reader.GetString(0), ct).ConfigureAwait(false) is not null;

    public async ValueTask SaveAsync(AccountId account, string season, JewelryBattleProgress progress, CancellationToken ct)
    {
        await database.ExecuteAsync("""
            INSERT INTO event_jewelry_battle(account_id,season_id,progress) VALUES (@account,@season,@progress)
            ON CONFLICT(account_id,season_id) DO UPDATE SET progress=excluded.progress;
            """, parameters =>
        {
            Bind(parameters, account, season);
            parameters.AddWithValue("@progress", JsonSerializer.Serialize(progress));
        }, ct).ConfigureAwait(false);
    }

    private static void Bind(SqliteParameterCollection parameters, AccountId account, string season)
    {
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@season", season);
    }
}
