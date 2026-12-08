using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteGuessNumberPersistence(SqliteDatabase database) : IGuessNumberPersistence
{
    public async ValueTask<GuessNumberState?> ReadAsync(string season, AccountId account, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT progress FROM event_guess_number WHERE season_id=@season AND account_id=@account;",
            p => Bind(p, season, account), r => JsonSerializer.Deserialize<GuessNumberState>(r.GetString(0))!, ct);

    public async ValueTask SaveAsync(string season, AccountId account, GuessNumberState state, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_guess_number(season_id, account_id, progress) VALUES(@season, @account, @progress)
            ON CONFLICT(season_id, account_id) DO UPDATE SET progress=excluded.progress;
            """, p =>
            {
                Bind(p, season, account);
                p.AddWithValue("@progress", JsonSerializer.Serialize(state));
            }, ct);

    private static void Bind(SqliteParameterCollection parameters, string season, AccountId account)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@account", account.Value);
    }
}
