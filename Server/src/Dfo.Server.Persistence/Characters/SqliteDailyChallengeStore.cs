using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Characters;

internal sealed class SqliteDailyChallengeStore(SqliteDatabase database) : IDailyChallengeStore
{
    public ValueTask<long?> FindPeriodAsync(CharacterId character, CancellationToken ct) =>
        database.ReadAsync<long?>(async (command, token) =>
        {
            command.CommandText = """
                SELECT period_start_utc_ticks FROM character_daily_challenge_periods WHERE character_id=@cid;
                """;
            command.Parameters.AddWithValue("@cid", character.Value);
            return (long?)await command.ExecuteScalarAsync(token).ConfigureAwait(false);
        }, ct);

    public ValueTask ReplaceAsync(CharacterId character, long period, IReadOnlyList<DailyChallengeSeedGroup> groups,
        CancellationToken ct) =>
        database.WriteAsync(async (command, token) =>
        {
            command.CommandText = """
                DELETE FROM character_daily_challenge_progress_events WHERE character_id=@cid;
                DELETE FROM character_invisible_flags WHERE character_id=@cid
                    AND EXISTS (SELECT 1 FROM character_daily_challenge_periods WHERE character_id=@cid)
                    AND slot_index IN (
                    SELECT track_like_id FROM character_daily_challenge_entries WHERE character_id=@cid AND group_index BETWEEN 0 AND 4
                );
                INSERT INTO character_daily_challenge_periods(character_id, period_start_utc_ticks) VALUES(@cid,@period)
                ON CONFLICT(character_id) DO UPDATE SET period_start_utc_ticks=excluded.period_start_utc_ticks;
                DELETE FROM character_daily_challenge_entries WHERE character_id=@cid AND group_index BETWEEN 0 AND 4;
                DELETE FROM character_daily_challenges WHERE character_id=@cid AND group_index BETWEEN 0 AND 4;
                """;
            command.Parameters.AddWithValue("@cid", character.Value);
            command.Parameters.AddWithValue("@period", period);
            await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            command.Parameters.Clear();
            command.Parameters.AddWithValue("@cid", character.Value);
            var groupIndex = command.Parameters.AddWithValue("@group", 0);
            var groupId = command.Parameters.AddWithValue("@id", 0);
            var entryIndex = command.Parameters.AddWithValue("@entry", 0);
            var questId = command.Parameters.AddWithValue("@quest", 0);
            var target = command.Parameters.AddWithValue("@target", 0);
            foreach (var group in groups)
            {
                command.CommandText = """
                    INSERT INTO character_daily_challenges(character_id,group_index,group_id) VALUES(@cid,@group,@id);
                    """;
                groupIndex.Value = group.Index;
                groupId.Value = group.ContentId;
                await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                command.CommandText = """
                    INSERT INTO character_daily_challenge_entries(character_id,group_index,entry_index,track_like_id,value_a,value_b)
                    VALUES(@cid,@group,@entry,@quest,@target,@target);
                    """;
                for (var index = 0; index < group.Entries.Count; index++)
                {
                    var entry = group.Entries[index];
                    entryIndex.Value = index;
                    questId.Value = entry.QuestId;
                    target.Value = entry.Target;
                    await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                }
            }
        }, ct);

    public async ValueTask<bool> AdvanceAsync(CharacterId character, long period, Guid source, int quest, CancellationToken ct)
    {
        var advanced = false;
        await database.WriteAsync(async (command, token) =>
        {
            command.Parameters.AddWithValue("@cid", character.Value);
            command.Parameters.AddWithValue("@period", period);
            command.Parameters.AddWithValue("@source", source.ToString("N"));
            command.Parameters.AddWithValue("@quest", quest);
            command.CommandText = """
                INSERT INTO character_daily_challenge_progress_events(character_id,source_id,quest_id)
                SELECT @cid,@source,@quest
                WHERE EXISTS (SELECT 1 FROM character_daily_challenge_periods WHERE character_id=@cid AND period_start_utc_ticks=@period)
                  AND EXISTS (SELECT 1 FROM character_daily_challenge_entries
                    WHERE character_id=@cid AND group_index BETWEEN 0 AND 4 AND track_like_id=@quest AND value_b>0)
                ON CONFLICT DO NOTHING;
                """;
            if (await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) == 0) return;
            command.CommandText = """
                UPDATE character_daily_challenge_entries SET value_b=value_b-1
                WHERE character_id=@cid AND group_index BETWEEN 0 AND 4 AND track_like_id=@quest AND value_b>0;
                """;
            if (await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) != 1)
                throw new InvalidDataException("A challenge objective must have exactly one assigned entry.");
            advanced = true;
        }, ct).ConfigureAwait(false);
        return advanced;
    }

    public async ValueTask<bool> MarkGroupClaimedAsync(CharacterId character, int index, DateTimeOffset at, CancellationToken ct)
    {
        var claimed = false;
        await database.WriteAsync(async (command, token) =>
        {
            command.CommandText = """
                UPDATE character_daily_challenges SET claimed_at=@at
                WHERE character_id=@cid AND group_index=@group AND claimed_at IS NULL;
                """;
            command.Parameters.AddWithValue("@cid", character.Value);
            command.Parameters.AddWithValue("@group", index);
            command.Parameters.AddWithValue("@at", at.ToUnixTimeSeconds());
            claimed = await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) == 1;
        }, ct).ConfigureAwait(false);
        return claimed;
    }

    public async ValueTask<bool> SetRemainingAsync(CharacterId character, long period, int quest, int remaining, CancellationToken ct)
    {
        var changed = false;
        await database.WriteAsync(async (command, token) =>
        {
            command.CommandText = """
                UPDATE character_daily_challenge_entries SET value_b=@remaining
                WHERE character_id=@cid AND group_index=4 AND track_like_id=@quest AND value_b<>@remaining
                  AND @remaining BETWEEN 0 AND value_a
                  AND EXISTS (SELECT 1 FROM character_daily_challenge_periods WHERE character_id=@cid AND period_start_utc_ticks=@period);
                """;
            command.Parameters.AddWithValue("@cid", character.Value);
            command.Parameters.AddWithValue("@period", period);
            command.Parameters.AddWithValue("@quest", quest);
            command.Parameters.AddWithValue("@remaining", remaining);
            changed = await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) != 0;
        }, ct).ConfigureAwait(false);
        return changed;
    }
}
