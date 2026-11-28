using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

public enum CareerChangeStatus
{
    Changed, InvalidState, WrongPlace, Trading, Unadvanced, SameCareer, Level, UnavailableCareer,
    AdvancementQuestCarried, SourceMissing, InvalidBook, Expired, InsufficientMaterials,
    InsufficientGold, EquipmentConflict
}

public sealed record CareerChangeResult(CareerChangeStatus Status, int PaidChangeCount = 0,
    int? GoldAfter = null, IReadOnlyList<MaterialDebit>? Debits = null);

public interface ICareerChangeDomainService
{
    ValueTask<CareerChangeResult> ChangeAsync(SelectedSessionIdentity session, byte growType, BusinessSlot? bookSlot,
        DateTimeOffset at, CancellationToken cancellationToken);
}
