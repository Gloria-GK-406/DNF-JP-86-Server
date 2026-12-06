using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteEventPersistence(SqliteDatabase database) : IEventPersistence
{
    public async ValueTask AcquireWriteAsync(CancellationToken ct) =>
        _ = await database.ExecuteAsync("UPDATE event_configuration SET revision=revision WHERE 0;", _ => { }, ct);

    public async ValueTask<bool> TryRecordConsumedRunAsync(int eventId, string season, AccountId account, Guid run, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_consumed_runs(event_id,season_id,account_id,run_id) VALUES(@id,@season,@account,@run)
            ON CONFLICT DO NOTHING;
            """, p =>
        {
            p.AddWithValue("@id", eventId);
            p.AddWithValue("@season", season);
            p.AddWithValue("@account", account.Value);
            p.AddWithValue("@run", run.ToString("N"));
        }, ct).ConfigureAwait(false) > 0;

    public ValueTask<EventConfiguration?> ConfigurationAsync(int id, CancellationToken ct) => database.ReadFirstAsync(
        "SELECT revision,input,parameters,state FROM event_configuration WHERE event_id=@id;",
        p => p.AddWithValue("@id", id), r =>
        {
            var configuration = JsonSerializer.Deserialize<EventConfiguration>(r.GetString(1))
                ?? throw new InvalidDataException("Invalid event configuration.");
            return configuration with
            {
                Revision = r.GetInt64(0),
                Parameters = r.IsDBNull(2) ? null : JsonSerializer.Deserialize<JsonElement>(r.GetString(2)),
                State = r.IsDBNull(3) ? null : JsonSerializer.Deserialize<JsonElement>(r.GetString(3)),
            };
        }, ct);
    public async ValueTask<bool> SaveAsync(int id, long revision, EventConfiguration config, CancellationToken ct) =>
        await database.ExecuteAsync("""
        INSERT INTO event_configuration(event_id,revision,input,parameters,state)
        SELECT @id,1,@input,@parameters,@state WHERE @rev=0 ON CONFLICT(event_id) DO NOTHING;
        UPDATE event_configuration SET revision=revision+1,input=@input,parameters=@parameters,state=@state
        WHERE event_id=@id AND revision=@rev AND @rev>0;
        """, p =>
        {
            p.AddWithValue("@id", id);
            p.AddWithValue("@rev", revision);
            p.AddWithValue("@input", JsonSerializer.Serialize(config));
            p.AddWithValue("@parameters", (object?)config.Parameters?.GetRawText() ?? DBNull.Value);
            p.AddWithValue("@state", (object?)config.State?.GetRawText() ?? DBNull.Value);
        }, ct) == 1;
}
