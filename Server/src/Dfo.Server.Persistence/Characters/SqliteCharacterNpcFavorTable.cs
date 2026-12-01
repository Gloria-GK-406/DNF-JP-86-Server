using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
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
                SELECT favor.npc_id, favor.points, favor.gifts_used, favor.period_start_utc_ticks, dye.part, dye.palette
                FROM character_npc_favor AS favor
                LEFT JOIN character_npc_dye AS dye
                    ON dye.character_id = favor.character_id AND dye.npc_id = favor.npc_id
                WHERE favor.character_id = @character ORDER BY favor.npc_id, dye.part;
                """;
            command.Parameters.AddWithValue("@character", character.Value);
            var records = new List<CharacterNpcFavorRecord>();
            await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
            var currentNpc = 0;
            List<NpcDyeColor>? colors = null;
            while (await reader.ReadAsync(token).ConfigureAwait(false))
            {
                var npcId = reader.GetInt32(0);
                if (npcId != currentNpc)
                {
                    currentNpc = npcId;
                    colors = reader.IsDBNull(4) ? null : new(NpcDyeColor.PartCount);
                    records.Add(new(npcId, ReadState(reader, 1), colors is null ? Array.Empty<NpcDyeColor>() : colors));
                }
                colors?.Add(new(reader.GetByte(4), reader.GetByte(5)));
            }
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

    public ValueTask SaveDyeAsync(CharacterId character, int npcId, IReadOnlyList<NpcDyeColor> colors, CancellationToken ct) =>
        database.WriteAsync(async (command, token) =>
        {
            command.CommandText = """
                INSERT INTO character_npc_dye(character_id, npc_id, part, palette)
                VALUES (@character, @npc, @part, @palette)
                ON CONFLICT(character_id, npc_id, part) DO UPDATE SET palette = excluded.palette;
                """;
            Bind(command, character, npcId);
            var part = command.Parameters.Add("@part", SqliteType.Integer);
            var palette = command.Parameters.Add("@palette", SqliteType.Integer);
            foreach (var color in colors)
            {
                part.Value = (int)color.Part;
                palette.Value = (int)color.Palette;
                await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            }
        }, ct);

    private static CharacterNpcFavorState ReadState(SqliteDataReader reader, int offset) =>
        new(reader.GetInt32(offset), checked((byte)reader.GetInt32(offset + 1)), reader.GetInt64(offset + 2));

    private static void Bind(SqliteCommand command, CharacterId character, int npcId)
    {
        command.Parameters.AddWithValue("@character", character.Value);
        command.Parameters.AddWithValue("@npc", npcId);
    }
}
