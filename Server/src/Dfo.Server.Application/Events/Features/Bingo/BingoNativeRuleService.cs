using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class BingoNativeRuleService(IBingoNativeDefinitionSource source,
    IStackableActionDefinitionSource actions, IItemPlacementRuleService placement)
{
    public async ValueTask<bool> HasBoardAsync(CancellationToken ct) =>
        await source.ReadAsync(ct).ConfigureAwait(false) is not null;

    public async ValueTask<BingoNativeRoundRules?> ReadRoundAsync(CancellationToken ct) =>
        await source.ReadAsync(ct).ConfigureAwait(false) is { } definition ? new(definition) : null;

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(CancellationToken ct)
    {
        if (await source.ReadAsync(ct).ConfigureAwait(false) is not { } definition)
            return new("PVF is missing the native Bingo board or reward table.");
        for (var band = 0; band < BingoNativeContent.BoxBands; band++)
            if (await actions.GetAsync(BingoNativeContent.FirstBoxItemId + band, ct).ConfigureAwait(false)
                is not { Action: StackableActionDefinition.BingoAction, IsReadable: true, BingoMaximumNumber: { } maximum }
                || maximum != (band + 1) * BingoNativeRules.NumberBandWidth)
                return new("PVF is missing a native Bingo cube.");
        foreach (var itemId in definition.Rewards.Select(reward => reward.ItemId).Distinct())
            if (await placement.PlacementForAsync(itemId, ct).ConfigureAwait(false) is not
                { WorldClass: ItemWorldClass.Interchangeable, Destination.Space: not (BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot) })
                return new($"PVF is missing native Bingo reward item {itemId}.");
        return new(null);
    }
}

internal sealed class BingoNativeRoundRules(BingoNativeContent definition)
{
    public bool MatchesAnswer(DateOnly day, uint answer) => answer == definition.Answers[(byte)day.Day];

    public BingoNativeReward RewardForStage(int stage) => definition.Rewards[stage - 1];

    public (byte Drawn, byte[] Marks) OpenBox(BingoNativeProgress state, int itemId)
    {
        const int width = BingoNativeRules.NumberBandWidth;
        var band = itemId - BingoNativeContent.FirstBoxItemId;
        var drawn = (byte)(band * width + Random.Shared.Next(1, width + 1));
        var board = definition.Boards[state.BoardKey];
        var marks = (byte[])state.Marks.Clone();
        for (var index = 0; index < board.Length; index++)
            if (board[index] == drawn) marks[index] = 1;
        return (drawn, marks);
    }
}
