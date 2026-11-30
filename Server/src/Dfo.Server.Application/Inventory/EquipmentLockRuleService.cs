namespace Dfo.Server.Application.Inventory;

internal sealed class EquipmentLockRuleService
{
    public TimeSpan UnlockDelay { get; } = TimeSpan.FromDays(3);
}
