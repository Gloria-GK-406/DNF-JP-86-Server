using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IPairPuzzleDefinitionSource
{
    ValueTask<PairPuzzleDefinition> ReadAsync(CancellationToken ct);
}

public interface IPairPuzzlePersistence
{
    ValueTask<PairPuzzleProgress?> ReadAsync(string season, AccountId account, CancellationToken ct);
    ValueTask SaveAsync(string season, AccountId account, PairPuzzleProgress progress, CancellationToken ct);
    ValueTask<bool> HasProgressAsync(string season, CancellationToken ct);
}

public interface IPairPuzzleDomainService
{
    ValueTask<PairPuzzleState?> StateAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask RecordLoginAsync(AccountId account, int level, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset now, CancellationToken ct);
    ValueTask<PairPuzzleResult> ChooseAsync(SelectedSessionIdentity session, PairPuzzleSelection selection, DateTimeOffset now, CancellationToken ct);
    ValueTask<PairPuzzleResult> RedeemAsync(SelectedSessionIdentity session, ushort points, DateTimeOffset now, CancellationToken ct);
}
