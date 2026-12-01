using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Characters;

public interface IMercenaryExpeditionDomainService
{
    ValueTask<IReadOnlyList<MercenaryRosterEntry>> ReadAsync(AccountId account, CancellationToken ct);
    ValueTask<bool> DispatchAsync(AccountId account, CharacterId character, byte area, byte period, CancellationToken ct);
    ValueTask<MercenarySettlement?> SettleAsync(AccountId account, CharacterId recipient, CharacterId character,
        bool claim, CancellationToken ct);
}

public interface IMercenaryExpeditionDomainStore
{
    ValueTask<IReadOnlyList<MercenaryAssignment>> ReadAsync(AccountId account, CancellationToken ct);
    ValueTask<bool> TryInsertAsync(AccountId account, MercenaryAssignment assignment, CancellationToken ct);
    ValueTask<bool> TryRemoveAsync(AccountId account, MercenaryAssignment assignment, CancellationToken ct);
}
