using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Inventory;

internal sealed class SqliteEquipmentUnlockDeadlineTable(SqliteDatabase database) : IEquipmentUnlockDeadlineTable
{
    public ValueTask<IReadOnlyList<DueEquipmentUnlock>> ReadDueAsync(DateTimeOffset at, CharacterId? character,
        int limit, CancellationToken ct) =>
        database.ReadAllAsync(
            """
            SELECT s.owner_id, s.list_type, s.slot_index, i.item_uid, i.equipment_unlock_at_utc_ticks
            FROM items i
            JOIN item_slots s ON s.core_uid = i.item_uid
            WHERE i.equipment_unlock_at_utc_ticks <= @at
              AND s.kind = 'world' AND s.owner_scope = 'character'
              AND (@character IS NULL OR s.owner_id = @character)
            ORDER BY i.equipment_unlock_at_utc_ticks, i.item_uid
            LIMIT @limit;
            """,
            parameters =>
            {
                parameters.AddWithValue("@at", at.UtcTicks);
                parameters.AddWithValue("@character", character is { } owner ? owner.Value : DBNull.Value);
                parameters.AddWithValue("@limit", limit);
            },
            reader =>
            {
                var owner = new CharacterId(reader.GetInt32(0));
                var container = ContainerId.ForCharacter(owner, (InventoryContainerType)reader.GetInt32(1));
                return new DueEquipmentUnlock(owner, container, reader.GetInt32(2), new(reader.GetInt32(3)),
                    new DateTimeOffset(reader.GetInt64(4), TimeSpan.Zero));
            }, ct);
}
