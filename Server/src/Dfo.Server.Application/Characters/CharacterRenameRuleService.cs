using System.Text;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

internal sealed class CharacterRenameRuleService(IItemUseRuleService itemUses)
{
    internal const string CardAction = "[character name change]";
    internal const int MallCard = 2682290;
    internal const int MallProduct = 100902;
    private const int MaxNameCharacters = 12;
    private static readonly TimeSpan MallCooldown = TimeSpan.FromDays(90);
    private static readonly TimeSpan OldNameRetention = TimeSpan.FromDays(180);

    public int MallItemId => MallCard;
    public bool IsMallCard(int itemId) => itemId == MallCard;
    public long MallHistoryCutoff(DateTimeOffset at) => (at - MallCooldown).ToUnixTimeSeconds();
    public long OldNameCutoff(DateTimeOffset at) => (at - OldNameRetention).ToUnixTimeSeconds();

    public CharacterNameShape InspectName(byte[] name)
    {
        var shape = CharacterNameRules.Inspect(name, 2, MaxNameCharacters * 3);
        return shape == CharacterNameShape.WellFormed && Encoding.UTF8.GetCharCount(name) > MaxNameCharacters
            ? CharacterNameShape.TooLong : shape;
    }

    public bool SupportsCard(BusinessInventorySpace space) => space is
        BusinessInventorySpace.QuickSlot or BusinessInventorySpace.Consumable or BusinessInventorySpace.Material
        or BusinessInventorySpace.Quest or BusinessInventorySpace.ExpertMaterial;

    public async ValueTask<ItemUseRule?> OrdinaryCardRuleAsync(ItemReference item, DateTimeOffset at, CancellationToken ct) =>
        IsUsableCard(item, at) && await itemUses.RuleForAsync(item.ItemId, ct).ConfigureAwait(false)
            is { Action: CardAction, IsReadable: true } rule ? rule : null;

    public CharacterRenameCardStatus JudgeActivation(ItemUseRule rule, ItemUseCandidate? candidate)
    {
        if (candidate?.Place is not (ItemUsePlace.Village or ItemUsePlace.SeriaRoom))
            return CharacterRenameCardStatus.OutsideTown;
        return itemUses.Judge(rule, candidate) == ItemUsability.Allowed
            ? CharacterRenameCardStatus.Activated : CharacterRenameCardStatus.Unavailable;
    }

    public bool MarriageBlocksRename(bool engaged, bool married) => engaged && !married;

    public bool IsHeldMallCard(ItemReference item, DateTimeOffset at) =>
        IsMallCard(item.ItemId) && item.Count > 0 && !item.Snapshot.Lifetime.IsExpired(at);

    public bool IsUsableMallCard(ItemReference item, DateTimeOffset at) =>
        IsMallCard(item.ItemId) && IsUsableCard(item, at);

    public async ValueTask<bool> MallLevelAllowedAsync(int level, CancellationToken ct) =>
        await itemUses.RuleForAsync(MallCard, ct).ConfigureAwait(false) is { IsReadable: true, MinimumLevel: > 0 } rule
        && level >= rule.MinimumLevel;

    private static bool IsUsableCard(ItemReference item, DateTimeOffset at)
    {
        var snapshot = item.Snapshot;
        return item.IsPile && item.Count > 0 && !snapshot.IsMirror && snapshot.SortLockFlag == 0
            && snapshot.EquipmentLockId == 0 && !snapshot.Lifetime.IsExpired(at);
    }
}
