using System.Text.Json;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Marriage;

internal sealed class SqliteMarriageDivorceDomainStore(SqliteDatabase database) : IMarriageDivorceDomainStore
{
    public async ValueTask<MarriageDivorceInvitation?> ReadInvitationAsync(Guid relationId, CancellationToken ct) =>
        (await database.ReadAllAsync("SELECT payload_json FROM marriage_divorce_invitations WHERE relation_id=@id",
            parameters => parameters.AddWithValue("@id", relationId.ToString("N")), ReadInvitation, ct).ConfigureAwait(false)).SingleOrDefault();

    public async ValueTask InsertInvitationAsync(MarriageDivorceInvitation invitation, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO marriage_divorce_invitations(relation_id,invitation_id,expires_at,payload_json)
            VALUES(@relation,@id,@expires,@payload)
            """, parameters =>
            {
                BindInvitation(parameters, invitation);
                parameters.AddWithValue("@expires", invitation.ExpiresAt.ToUnixTimeMilliseconds());
                parameters.AddWithValue("@payload", JsonSerializer.Serialize(invitation));
            }, ct).ConfigureAwait(false);

    public async ValueTask<bool> RemoveInvitationAsync(MarriageDivorceInvitation invitation, CancellationToken ct) =>
        await database.ExecuteAsync("""
            DELETE FROM marriage_divorce_invitations WHERE relation_id=@relation AND invitation_id=@id
            """, parameters => BindInvitation(parameters, invitation), ct).ConfigureAwait(false) == 1;

    public ValueTask<IReadOnlyList<MarriageDivorceInvitation>> ExpiredAsync(DateTimeOffset now, CancellationToken ct) =>
        database.ReadAllAsync("SELECT payload_json FROM marriage_divorce_invitations WHERE expires_at<=@now ORDER BY expires_at, relation_id",
            parameters => parameters.AddWithValue("@now", now.ToUnixTimeMilliseconds()), ReadInvitation, ct);

    public async ValueTask<bool> IsCoolingDownAsync(CharacterId character, DateTimeOffset now, CancellationToken ct) =>
        (await database.ReadAllAsync("SELECT 1 FROM marriage_divorce_cooldowns WHERE character_id=@id AND eligible_at>@now",
            parameters =>
            {
                parameters.AddWithValue("@id", character.Value);
                parameters.AddWithValue("@now", now.ToUnixTimeMilliseconds());
            }, reader => reader.GetInt32(0), ct).ConfigureAwait(false)).Count != 0;

    public async ValueTask RecordCooldownAsync(CharacterId first, CharacterId second, DateTimeOffset until, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO marriage_divorce_cooldowns(character_id,eligible_at) VALUES(@first,@until),(@second,@until)
            ON CONFLICT(character_id) DO UPDATE SET eligible_at=excluded.eligible_at
            """, parameters =>
            {
                parameters.AddWithValue("@first", first.Value);
                parameters.AddWithValue("@second", second.Value);
                parameters.AddWithValue("@until", until.ToUnixTimeMilliseconds());
            }, ct).ConfigureAwait(false);

    private static MarriageDivorceInvitation ReadInvitation(SqliteDataReader reader) =>
        JsonSerializer.Deserialize<MarriageDivorceInvitation>(reader.GetString(0))
        ?? throw new InvalidDataException("Invalid marriage divorce invitation.");

    private static void BindInvitation(SqliteParameterCollection parameters, MarriageDivorceInvitation invitation)
    {
        parameters.AddWithValue("@relation", invitation.RelationId.ToString("N"));
        parameters.AddWithValue("@id", invitation.Id.ToString("N"));
    }
}
