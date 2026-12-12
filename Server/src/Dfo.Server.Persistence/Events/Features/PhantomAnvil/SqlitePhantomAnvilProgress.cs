using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqlitePhantomAnvilProgress(SqliteDatabase database) : IPhantomAnvilProgress
{
    public async ValueTask<int?> ReadAsync(AccountId account, string season, string key, CancellationToken ct)
    {
        var values = await database.ReadAllAsync("""
            SELECT value FROM phantom_anvil_progress WHERE account_id=@account AND season=@season AND claim_key=@key;
            """, parameters => Bind(parameters, account, season, key), row => row.GetInt32(0), ct);
        return values.Count == 0 ? null : values.Single();
    }

    public async ValueTask<bool> TryRecordAsync(AccountId account, string season, string key, int value, CancellationToken ct)
    {
        var inserted = false;
        await database.WriteAsync(async (command, token) =>
        {
            command.CommandText = """
                INSERT INTO phantom_anvil_progress(account_id, season, claim_key, value)
                VALUES (@account, @season, @key, @value) ON CONFLICT(account_id, season, claim_key) DO NOTHING;
                """;
            Bind(command.Parameters, account, season, key);
            command.Parameters.AddWithValue("@value", value);
            inserted = await command.ExecuteNonQueryAsync(token) == 1;
        }, ct);
        return inserted;
    }

    private static void Bind(SqliteParameterCollection parameters, AccountId account, string season, string key)
    {
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@key", key);
    }
}
