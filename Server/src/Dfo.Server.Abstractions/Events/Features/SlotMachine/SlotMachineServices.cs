using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface ISlotMachineDomainService
{
    ValueTask<SlotMachineView?> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<SlotMachineResult> PlayAsync(SelectedSessionIdentity session, SlotMachineAction action, CancellationToken ct);
    ValueTask<bool> RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level, DateTimeOffset at,
        CancellationToken ct);
}

public interface ISlotMachinePersistence
{
    ValueTask<SlotMachineDay?> ReadAsync(AccountId account, string season, DateOnly day, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, DateOnly day, SlotMachineDay state, CancellationToken ct);
}
