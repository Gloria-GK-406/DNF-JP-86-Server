using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Characters;

internal sealed class SqliteCharacterNpcFavorTable(SqliteDatabase database) : ICharacterNpcFavorTable
{
    public ValueTask<CharacterNpcFavorState?> ReadAsync(CharacterId character, int npcId, CancellationToken ct) =>
        database.ReadAsync<CharacterNpcFavorState?>(async (command, token) =>
        {
            command.CommandText = """
                SELECT points, gifts_used, period_start_utc_ticks FROM character_npc_favor
                WHERE character_id = @character AND npc_id = @npc;
                """;
            Bind(command, character, npcId);
            await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
            return await reader.ReadAsync(token).ConfigureAwait(false)
                ? ReadState(reader, 0)
                : null;
        }, ct);

    public ValueTask<IReadOnlyList<CharacterNpcFavorRecord>> ReadAllAsync(CharacterId character, CancellationToken ct) =>
        database.ReadAsync<IReadOnlyList<CharacterNpcFavorRecord>>(async (command, token) =>
        {
            command.CommandText = """
                SELECT npc_id, points, gifts_used, period_start_utc_ticks FROM character_npc_favor
                WHERE character_id = @character ORDER BY npc_id;
                """;
            command.Parameters.AddWithValue("@character", character.Value);
            var records = new List<CharacterNpcFavorRecord>();
            await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
            while (await reader.ReadAsync(token).ConfigureAwait(false))
                records.Add(new(reader.GetInt32(0), ReadState(reader, 1)));
            return records;
        }, ct);

    public ValueTask SaveAsync(CharacterId character, int npcId, CharacterNpcFavorState state, CancellationToken ct) =>
        database.WriteAsync(async (command, token) =>
        {
            command.CommandText = """
                INSERT INTO character_npc_favor(character_id, npc_id, points, gifts_used, period_start_utc_ticks)
                VALUES (@character, @npc, @points, @used, @period)
                ON CONFLICT(character_id, npc_id) DO UPDATE SET
                    points = excluded.points, gifts_used = excluded.gifts_used, period_start_utc_ticks = excluded.period_start_utc_ticks;
                """;
            Bind(command, character, npcId);
            command.Parameters.AddWithValue("@points", state.Points);
            command.Parameters.AddWithValue("@used", (int)state.GiftsUsed);
            command.Parameters.AddWithValue("@period", state.PeriodStartUtcTicks);
            await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
        }, ct);

    private static CharacterNpcFavorState ReadState(SqliteDataReader reader, int offset) =>
        new(reader.GetInt32(offset), checked((byte)reader.GetInt32(offset + 1)), reader.GetInt64(offset + 2));

    private static void Bind(SqliteCommand command, CharacterId character, int npcId)
    {
        command.Parameters.AddWithValue("@character", character.Value);
        command.Parameters.AddWithValue("@npc", npcId);
    }
}
