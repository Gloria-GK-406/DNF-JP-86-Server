using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.World;

internal sealed record PublicUpgradeOptions(bool Enabled, byte TownId, byte AreaId, int MaxSpectators,
    int MaxGoldPerGift, int MaxCubesPerGift);

internal sealed class PublicUpgradeRuleService(PublicUpgradeOptions options, IAccountMaterialRuleService materials)
{
    private static readonly TimeSpan AttemptDuration = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan InterruptionDuration = TimeSpan.FromSeconds(30);

    private readonly int maxSpectators = Math.Clamp(options.MaxSpectators, 1, 100);
    private readonly int maxGold = Math.Clamp(options.MaxGoldPerGift, 0, 5_000_000);
    private readonly int maxCubes = Math.Clamp(options.MaxCubesPerGift, 0, 1000);

    public bool Enabled => options.Enabled;

    public bool CanOpen(TownAreaMember host, ushort x, ushort y) =>
        Enabled && host.SharesTownPresence && host.Area.Instance == 0
        && host.Area.TownId == options.TownId && host.Area.AreaId == options.AreaId && (x != 0 || y != 0);

    public bool CanAdmitSpectator(int spectatorCount) => spectatorCount < maxSpectators;

    public bool CanDonate(ReinforcementContribution balance, bool sameAccount, int gold, int cubes) =>
        !sameAccount && gold >= 0 && cubes >= 0 && (gold > 0 || cubes > 0)
        && gold <= maxGold && cubes <= maxCubes
        && balance.Gold <= int.MaxValue - gold && balance.ClearCubes <= int.MaxValue - cubes;

    public MaterialCost CubeDonationCost(int count) => materials.CostFor(AccountMaterialKind.ClearCube, count);

    public DateTimeOffset AttemptDeadline(DateTimeOffset now) => now + AttemptDuration;

    public DateTimeOffset InterruptionDeadline(DateTimeOffset now) => now + InterruptionDuration;
}
