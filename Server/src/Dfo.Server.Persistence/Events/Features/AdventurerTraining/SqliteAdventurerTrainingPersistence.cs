using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteAdventurerTrainingPersistence(SqliteDatabase database) : IAdventurerTrainingPersistence
{
    public ValueTask<AdventurerTrainingProgress?> ReadAsync(AccountId account, string season, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT progress FROM event_adventurer_training WHERE account_id=@account AND season_id=@season;
            """, p => Bind(p, account, season),
            r => JsonSerializer.Deserialize<AdventurerTrainingProgress>(r.GetString(0))
                ?? throw new InvalidDataException("Missing adventurer training progress."), ct);

    public async ValueTask SaveAsync(AccountId account, string season, AdventurerTrainingProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_adventurer_training(account_id, season_id, progress)
            VALUES (@account, @season, @progress)
            ON CONFLICT(account_id, season_id) DO UPDATE SET progress=excluded.progress;
            """, p =>
            {
                Bind(p, account, season);
                p.AddWithValue("@progress", JsonSerializer.Serialize(progress));
            }, ct);

    private static void Bind(SqliteParameterCollection parameters, AccountId account, string season)
    {
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@season", season);
    }
}
