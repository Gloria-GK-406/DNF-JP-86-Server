using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Data.Game;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.World.BossTower;

internal sealed class DailyBossTowerRuleService(IDungeonDefinitionSource dungeons, IBossTowerRuleService tower,
    ITownDefinitionSource towns, int clearFragments)
{
    private const int FirstTicketClear = 5;
    private const int LastTicketClear = 10;
    private const int FirstTicketClaimFlag = 1;
    private const int LastTicketClaimFlag = 2;
    private const int AllTicketClaimFlags = FirstTicketClaimFlag | LastTicketClaimFlag;
    private const int FragmentItemId = 2749094;

    internal static string TicketEligibilityDescription =>
        $"达到领主之塔入场等级后，当天通关推荐普通地下城 {FirstTicketClear}、{LastTicketClear} 次，可在活动页各领取一张邀请函。";

    internal static TownNpcPlacement EventNpc { get; } = new(2, 9, new(530, 182) { NpcId = 20117 }, FacesLeft: true);

    internal ItemDeliveryGrant TowerCompletionReward { get; } = new(FragmentItemId, clearFragments);

    internal static int ReadClearFragments(IConfiguration configuration)
    {
        var count = configuration.GetValue("DailyBossTower:ClearFragments", 15);
        if (count is < 1 or > 100)
            throw new InvalidOperationException("DailyBossTower:ClearFragments must be between 1 and 100.");
        return count;
    }

    internal bool CanRecordAnotherClear(int recordedClears) => recordedClears < LastTicketClear;

    internal static bool AcceptsQuota(UsageQuotaKey key, UsageQuotaValue value) => key.Day is not null && value.LastUsedAt is null
        && (key.Name switch
        {
            "recommended-clears" or "page-clears" => value.UsedCount <= LastTicketClear,
            "page-claims" => value.UsedCount is >= FirstTicketClaimFlag and <= AllTicketClaimFlags,
            "tower-clear" => value.UsedCount == 1,
            _ => false,
        });

    // The previous implementation mailed every reached milestone with the clear's transaction.
    internal int LegacyClaimFlags(int legacyClears) => legacyClears >= LastTicketClear ? AllTicketClaimFlags
        : legacyClears >= FirstTicketClear ? FirstTicketClaimFlag : 0;

    internal (int Flag, ItemDeliveryGrant Reward)? TicketClaim(uint tier, int clears, int claimedFlags)
    {
        var flag = tier switch
        {
            0 when clears >= FirstTicketClear => FirstTicketClaimFlag,
            1 when clears >= LastTicketClear => LastTicketClaimFlag,
            _ => 0,
        };
        return flag != 0 && (claimedFlags & flag) == 0 ? (flag, new(tower.TicketItemId, 1)) : null;
    }

    internal async ValueTask<bool> CanPlaceEventNpcAsync(CancellationToken ct)
    {
        var area = (await towns.GetAsync(EventNpc.TownId, ct).ConfigureAwait(false))?.AreaAt(EventNpc.AreaId);
        if (area is null)
            return false;

        var map = area.MapPath;
        var split = map.LastIndexOf('/') + 1;
        foreach (var path in new[] { map, map.Insert(split, "(r)"), map.Insert(split, "(f)") })
            if ((await towns.GetNpcIdsAsync(path, ct).ConfigureAwait(false)).Contains(EventNpc.Position.NpcId))
                return false;
        return true;
    }

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct)
    {
        var definition = await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false);
        return definition is not null && DungeonRecommendation.IsRecommended(definition, level)
            && level >= (await tower.DefinitionAsync(ct).ConfigureAwait(false)).Admission.MinimumRequiredLevel;
    }
}
