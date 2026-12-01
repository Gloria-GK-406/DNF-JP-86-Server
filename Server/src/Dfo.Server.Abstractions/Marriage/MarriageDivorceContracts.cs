using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Marriage;

public sealed record MarriageDivorceInvitation(Guid Id, Guid RelationId, Guid ServerRunId, SelectedSessionIdentity Applicant,
    SelectedSessionIdentity Recipient, DateTimeOffset ExpiresAt);

public enum MarriageDivorceStatus { Succeeded, Unavailable, InsufficientFunds, Expired }

public sealed record MarriageDivorceResult(MarriageDivorceStatus Status, CharacterId? FormerPartner = null,
    int? CarriedGold = null, MarriageDivorceInvitation? AnsweredInvitation = null);

public interface IMarriageDivorceDomainService
{
    ValueTask<MarriageDivorceResult> ForceAsync(SelectedSessionIdentity actor, CancellationToken ct);
    ValueTask<MarriageDivorceStatus> InviteAsync(SelectedSessionIdentity applicant, SelectedSessionIdentity recipient, CancellationToken ct);
    ValueTask<MarriageDivorceInvitation?> ReceivedAsync(SelectedSessionIdentity actor, CancellationToken ct);
    ValueTask<MarriageDivorceResult> RespondAsync(MarriageDivorceInvitation expected, byte outcome, CancellationToken ct);
    ValueTask<IReadOnlyList<MarriageDivorceInvitation>> ExpiredAsync(CancellationToken ct);
    ValueTask<bool> ExpireAsync(MarriageDivorceInvitation invitation, CancellationToken ct);
}

public interface IMarriageDivorceDomainStore
{
    ValueTask<MarriageDivorceInvitation?> ReadInvitationAsync(Guid relationId, CancellationToken ct);
    ValueTask InsertInvitationAsync(MarriageDivorceInvitation invitation, CancellationToken ct);
    ValueTask<bool> RemoveInvitationAsync(MarriageDivorceInvitation invitation, CancellationToken ct);
    ValueTask<IReadOnlyList<MarriageDivorceInvitation>> ExpiredAsync(DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> IsCoolingDownAsync(CharacterId character, DateTimeOffset now, CancellationToken ct);
    ValueTask RecordCooldownAsync(CharacterId first, CharacterId second, DateTimeOffset until, CancellationToken ct);
}
