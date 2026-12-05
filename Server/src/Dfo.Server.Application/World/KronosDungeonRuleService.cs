using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class KronosDungeonRuleService(ITownDefinitionSource towns, IItemPlacementRuleService placements,
    int normalReward, int guildReward) : IOnlineRefilledTicketRule
{
    public const int NormalDungeonId = 4112;
    public const int GuildDungeonId = 4113;
    private const byte TownId = 108;
    private const byte GateAreaId = 1;
    private const int WorldMapId = 113;
    private const byte MinimumLevel = 50;
    private const int NormalTicketId = 10005947;
    public const int GuildTicketId = 10005948;
    public static TownNpcPlacement EntranceNpc { get; } = new(2, 4, new(670, 205) { NpcId = 20091 }, FacesLeft: false);
    public int TicketItemId => NormalTicketId;

    private readonly ItemDeliveryGrant normal = FragmentGrant(normalReward);
    private readonly ItemDeliveryGrant guild = FragmentGrant(guildReward);

    public static bool Supports(int dungeonId) => dungeonId is NormalDungeonId or GuildDungeonId;
    public static bool CanRefillTickets(byte? level) => level >= MinimumLevel;

    public static bool IsEntryRequest(DungeonEntryContext context) =>
        Supports(context.DungeonId) && context.RequestMode == 0 && context.PracticeMode == 0
        && context.MirrorQuestId is null && context.Facts.Intent.Kind == DungeonEntryIntentKind.Interactive;

    public static bool AllowsDifficulty(int dungeonId, DungeonDifficulty difficulty) =>
        difficulty == (dungeonId == GuildDungeonId ? DungeonDifficulty.Tier2 : DungeonDifficulty.Normal);

    public static bool RequiresSameGuild(int dungeonId, int participantCount) =>
        dungeonId == GuildDungeonId && participantCount > 1;

    public static bool IsEventGate(CharacterPositionState? position) => position is { TownId: TownId, AreaId: GateAreaId };

    public static bool RequiresTownAdmission(byte sourceTown, byte destinationTown) =>
        destinationTown == TownId && sourceTown != destinationTown;

    public static DungeonAdmissionOptions AdmissionFor(int dungeonId) => new()
    {
        RequireMinimumLevel = true,
        EnforceOrdinaryDifficulty = false,
        ConsumesFatigue = false,
        RequiredItemsOverride =
        [new(dungeonId == GuildDungeonId ? GuildTicketId : NormalTicketId, 1, true) { AllowSharedMaterial = false }],
    };

    public async ValueTask<bool> HasEntranceAsync(CancellationToken ct) =>
        (await towns.GetAsync(TownId, ct).ConfigureAwait(false))?.AreaAt(GateAreaId) is
            { Kind: TownAreaKind.DungeonGate, Operand1: WorldMapId };

    public async ValueTask<bool> CanPlaceEntranceNpcAsync(CancellationToken ct)
    {
        if (!await HasEntranceAsync(ct).ConfigureAwait(false)) return false;
        var plaza = (await towns.GetAsync(EntranceNpc.TownId, ct).ConfigureAwait(false))?.AreaAt(EntranceNpc.AreaId);
        return plaza is not null && !(await towns.GetNpcIdsAsync(plaza.MapPath, ct).ConfigureAwait(false))
            .Contains(EntranceNpc.Position.NpcId);
    }

    public ItemDeliveryGrant Reward(int dungeonId) => dungeonId == GuildDungeonId ? guild : normal;

    public async ValueTask<IReadOnlyList<DailyRefillRule>> TicketRefillsAsync(CancellationToken ct)
    {
        var rules = new List<DailyRefillRule>(2);
        foreach (var itemId in new[] { NormalTicketId, GuildTicketId })
        {
            var item = await placements.PlacementForAsync(itemId, ct).ConfigureAwait(false);
            if (item is not { ItemKind: > 0, WorldClass: ItemWorldClass.Interchangeable })
                throw new InvalidDataException($"Kronos ticket {itemId} has no usable item placement.");
            rules.Add(new(itemId, 3, DateTimeOffset.MaxValue, DailyRefillMode.Add,
                item.StackLimit, item.ItemKind, item.Destination));
        }
        return rules;
    }

    private static ItemDeliveryGrant FragmentGrant(int count) => count is >= 1 and <= 100
        ? new(10006061, count)
        : throw new ArgumentOutOfRangeException(nameof(count), "Kronos fragment rewards must be between 1 and 100.");
}

internal sealed class KronosGuildTicketRule : IOnlineRefilledTicketRule
{
    public int TicketItemId => KronosDungeonRuleService.GuildTicketId;
}
