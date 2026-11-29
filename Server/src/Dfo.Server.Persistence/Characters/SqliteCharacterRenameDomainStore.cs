using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Characters;

internal sealed class SqliteCharacterRenameDomainStore(SqliteDatabase database) : ICharacterRenameDomainStore
{
    private static readonly object Present = new();

    public async ValueTask<bool> HasPendingAsync(CharacterId character, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT 1 FROM character_rename_pending WHERE character_id=@cid",
            p => p.AddWithValue("@cid", character.Value), _ => Present, ct).ConfigureAwait(false) is not null;

    public async ValueTask<bool> TrySetPendingAsync(CharacterId character, BusinessSlot source, int itemId, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO character_rename_pending(character_id,space,slot_index,item_id) VALUES(@cid,@space,@slot,@item)
            ON CONFLICT(character_id) DO NOTHING
            """, p =>
        {
            p.AddWithValue("@cid", character.Value);
            p.AddWithValue("@space", (int)source.Space);
            p.AddWithValue("@slot", source.Index);
            p.AddWithValue("@item", itemId);
        }, ct).ConfigureAwait(false) == 1;

    public async ValueTask ClearPendingAsync(CharacterId character, CancellationToken ct) =>
        _ = await database.ExecuteAsync("DELETE FROM character_rename_pending WHERE character_id=@cid",
            p => p.AddWithValue("@cid", character.Value), ct).ConfigureAwait(false);

    public async ValueTask<bool> ChangedSinceAsync(CharacterId character, long since, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT 1 FROM character_rename_history WHERE character_id=@cid AND changed_at>@since LIMIT 1
            """, p =>
        {
            p.AddWithValue("@cid", character.Value);
            p.AddWithValue("@since", since);
        }, _ => Present, ct).ConfigureAwait(false) is not null;

    public async ValueTask<bool> IsNameReservedAsync(byte[] name, long since, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT 1 FROM character_rename_history WHERE old_name=@name AND reserved=1 AND changed_at>@since LIMIT 1
            """, p =>
        {
            p.AddWithValue("@name", name);
            p.AddWithValue("@since", since);
        }, _ => Present, ct).ConfigureAwait(false) is not null;

    public async ValueTask<bool> TryChangeNameAsync(AccountId account, CharacterId character, byte[] oldName, byte[] newName,
        string displayName, CancellationToken ct) =>
        await database.ExecuteAsync("""
            UPDATE characters SET name=@display, name_bytes=@new
            WHERE character_id=@cid AND account_id=@aid AND delete_flag=0
                AND coalesce(name_bytes,cast(name AS BLOB))=@old
                AND NOT EXISTS (
                    SELECT 1 FROM characters
                    WHERE delete_flag=0 AND coalesce(name_bytes,cast(name AS BLOB))=@new
                )
            """, p =>
        {
            p.AddWithValue("@display", displayName);
            p.AddWithValue("@new", newName);
            p.AddWithValue("@old", oldName);
            p.AddWithValue("@aid", account.Value);
            p.AddWithValue("@cid", character.Value);
        }, ct).ConfigureAwait(false) == 1;

    public async ValueTask RecordAsync(CharacterId character, byte[] oldName, long changedAt, bool reserveOldName, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO character_rename_history(character_id,old_name,changed_at,reserved) VALUES(@cid,@old,@at,@reserved)
            """, p =>
        {
            p.AddWithValue("@cid", character.Value);
            p.AddWithValue("@old", oldName);
            p.AddWithValue("@at", changedAt);
            p.AddWithValue("@reserved", reserveOldName ? 1 : 0);
        }, ct).ConfigureAwait(false);
}
