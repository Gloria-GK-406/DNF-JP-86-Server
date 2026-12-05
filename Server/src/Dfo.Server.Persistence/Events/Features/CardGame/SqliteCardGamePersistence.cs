using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteCardGamePersistence(SqliteDatabase database) : ICardGamePersistence
{
    public ValueTask<CardGameProgress?> LoadAsync(AccountId account, string season, CancellationToken ct) =>
        database.ReadFirstAsync("SELECT progress FROM event_card_game WHERE account_id=@account AND season_id=@season;",
            p => Bind(p, account, season),
            r => JsonSerializer.Deserialize<CardGameProgress>(r.GetString(0))
                ?? throw new InvalidDataException("Card game progress row is empty."), ct);

    public async ValueTask SaveAsync(AccountId account, string season, CardGameProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_card_game(account_id,season_id,progress) VALUES(@account,@season,@progress)
            ON CONFLICT(account_id,season_id) DO UPDATE SET progress=excluded.progress;
            """, p =>
            {
                Bind(p, account, season);
                p.AddWithValue("@progress", JsonSerializer.Serialize(progress));
            }, ct);

    private static void Bind(SqliteParameterCollection p, AccountId account, string season)
    {
        p.AddWithValue("@account", account.Value);
        p.AddWithValue("@season", season);
    }
}
