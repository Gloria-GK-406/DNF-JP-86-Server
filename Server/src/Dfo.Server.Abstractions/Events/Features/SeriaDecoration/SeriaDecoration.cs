using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public sealed record SeriaDecorationProgress(int Stage = 0, int Issued = 0, long LastGrantDay = 0);

public interface ISeriaDecorationPersistence
{
    ValueTask<SeriaDecorationProgress?> ReadAsync(CharacterId character, string season, CancellationToken ct);
    ValueTask<bool> HasProgressAsync(string season, CancellationToken ct);
    ValueTask SaveAsync(CharacterId character, string season, SeriaDecorationProgress progress, CancellationToken ct);
}

public enum SeriaDecorationOutcome { Viewed, Closed, WrongRoom, AlreadyClaimed, AllMaterialsIssued, Mailed, MissingMaterial, StaleStage, Decorated, Complete }

public sealed record SeriaDecorationResult(SeriaDecorationOutcome Outcome, int Stage = 0,
    MaterialDebit? Debit = null, int MaterialCount = 0, int RewardGold = 0);

public interface ISeriaDecorationDomainService
{
    ValueTask<int?> ProjectionAsync(CharacterId character, byte town, byte area, DateTimeOffset now, CancellationToken ct);
    ValueTask<SeriaDecorationResult> ViewAsync(SelectedSessionIdentity session, CancellationToken ct);
    ValueTask<SeriaDecorationResult> ClaimAsync(SelectedSessionIdentity session, CancellationToken ct);
    ValueTask<SeriaDecorationResult> DecorateAsync(SelectedSessionIdentity session, BusinessSlot? slot, int? expectedStage, CancellationToken ct);
}
