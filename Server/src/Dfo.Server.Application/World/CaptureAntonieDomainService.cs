using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.World;

internal sealed record CaptureAntonieOptions(int ChancePercent, int LimitSeconds,
    int RewardItemId, IReadOnlySet<int> DungeonIds)
{
    internal static CaptureAntonieOptions Read(IConfiguration configuration)
    {
        var section = configuration.GetSection("CaptureAntonie");
        var options = new CaptureAntonieOptions(section.GetValue("ChancePercent", 35), section.GetValue("LimitSeconds", 0),
            section.GetValue("RewardItemId", 10004568),
            section.GetSection("DungeonIds").GetChildren().Select(child => child.Get<int>()).ToHashSet());
        if (options.ChancePercent is < 0 or > 100 || options.LimitSeconds < 0
            || options.RewardItemId <= 0 || options.DungeonIds.Any(id => id <= 0))
            throw new InvalidDataException("CaptureAntonie options have an out-of-range value.");
        return options;
    }
}

internal sealed class CaptureAntonieRuleService(CaptureAntonieOptions options, IDungeonDefinitionSource dungeons,
    IItemPlacementRuleService items, IEntryPlacementRuleService placement)
{
    private const int OfferSalt = -0x414E544F;
    internal const int EggJarNpcId = 3018;

    internal bool OwnsShop(int npcId) => npcId == EggJarNpcId;

    internal ValueTask<bool> IsEggJarAreaAsync(byte townId, byte areaId, CancellationToken ct) =>
        placement.IsSeriaRoomAsync(townId, areaId, ct);

    internal async ValueTask<TownNpcPlacement?> ResolveEggJarAsync(byte townId, byte areaId, CancellationToken ct) =>
        await IsEggJarAreaAsync(townId, areaId, ct).ConfigureAwait(false)
            ? new TownNpcPlacement(townId, areaId, new(650, 225) { NpcId = EggJarNpcId }, FacesLeft: true)
            : null;

    internal bool OffersCapture(DungeonLayout layout) => layout.ConsumesFatigue && !layout.IsPractice
        && layout.Mode.Kind == DungeonRunKind.Ordinary && !layout.Purpose.IsQuestLinked
        && !layout.ClearsOnConditions && !layout.IgnoresDefaultClear && layout.BossRoomEntrance is null
        && (options.DungeonIds.Count == 0 || options.DungeonIds.Contains(layout.DungeonId))
        && Rolls(layout, OfferSalt).Hits(options.ChancePercent, 100);

    internal async ValueTask<CaptureAntoniePlan?> SelectAsync(DungeonLayout layout, IReadOnlyList<byte> levels,
        DateTimeOffset startedAt, CancellationToken ct)
    {
        var rooms = layout.Cells.Keys.Where(cell => layout.KindOf(cell) == DungeonRoomKind.Ordinary
            && layout.CanTraverse(layout.StartCell, cell)).OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ToArray();
        if (rooms.Length == 0 || levels.Any(level => level < 20)) return null;

        var definition = await dungeons.GetAsync(layout.DungeonId, ct).ConfigureAwait(false);
        if (definition is null || levels.Any(level => !DungeonRecommendation.IsRecommended(definition, level))) return null;
        if (await items.PlacementForAsync(options.RewardItemId, ct).ConfigureAwait(false) is null
            || await items.IsEquipmentAsync(options.RewardItemId, ct).ConfigureAwait(false))
            return null;

        // The weights come from the mission-unit order. The reward index follows the separate
        // reward table, whose first two rows reverse the unit order.
        var random = Rolls(layout, OfferSalt + 1);
        var (monster, rewardRow, count) = random.Next(100) switch
        {
            <= 40 => (120121, (byte)1, 1),
            <= 80 => (120120, (byte)0, 1),
            <= 90 => (120122, (byte)2, 2),
            _ => (120123, (byte)3, 2),
        };
        return new(rooms[random.Next(rooms.Length) - 1], monster, rewardRow, options.RewardItemId, count,
            options.LimitSeconds == 0 ? null : startedAt.AddSeconds(options.LimitSeconds));
    }

    private static DropRandom Rolls(DungeonLayout layout, int salt) =>
        new(DropRandom.SeedFor(layout.Seed, layout.StartRoomMapId, layout.StartCell.X, layout.StartCell.Y, salt));
}

internal sealed class CaptureAntonieDomainService(CaptureAntonieRuleService rules, ICharacterDomainService characters,
    IEventManagementDomainService activities, IMailboxDomainService mailbox, IOnlineCharacterRuntimeDomainService online)
    : ICaptureAntonieDomainService
{
    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at,
        CancellationToken ct) => !rules.OwnsShop(npcId)
        || online.StandingOf(session) is { Area: var area }
        && await activities.IsOpenAsync<CaptureAntonieEvent>(at, ct).ConfigureAwait(false)
        && await rules.IsEggJarAreaAsync(area.TownId, area.AreaId, ct).ConfigureAwait(false);

    public async ValueTask<DungeonLayout> PrepareAsync(DungeonLayout layout, IReadOnlyList<DungeonRunParticipant> participants,
        DateTimeOffset startedAt, CancellationToken ct)
    {
        if (!rules.OffersCapture(layout)
            || !await activities.IsOpenAsync<CaptureAntonieEvent>(startedAt, ct).ConfigureAwait(false)) return layout;

        var levels = new List<byte>(participants.Count);
        foreach (var participant in participants)
        {
            var progress = await characters.Get(participant.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
            if (progress is null) return layout;
            levels.Add(progress.Level);
        }
        var plan = await rules.SelectAsync(layout, levels, startedAt, ct).ConfigureAwait(false);
        return plan is null ? layout : layout with { CaptureAntonie = plan };
    }

    public async ValueTask<CaptureAntonieResult?> SettleAsync(DungeonRunState run, CharacterId recipient, DateTimeOffset now,
        CancellationToken ct)
    {
        if (run.Layout.CaptureAntonie is not { } plan || run.ClearedAt is not { } clearedAt
            || !run.ClearParticipants.Any(member => member.CharacterId == recipient))
            return null;

        var captured = run.Kills.Any(kill => kill.IsCaptureAntonieTarget && kill.Actor.Cell == plan.Cell);
        var succeeded = captured && (plan.Deadline is null || clearedAt <= plan.Deadline.Value);
        if (succeeded)
        {
            await mailbox.SendAsync(MailBuilder.FromSystem(recipient)
                .WithDeliveryKey($"capture-antonie:{run.RunId.Value:N}:{recipient.Value}")
                .WithText("抓捕活动奖励", "本局抓捕任务已完成，请领取附件。")
                .ExpiresAt(now.AddDays(3))
                .AddStackable(plan.RewardItemId, plan.RewardCount)
                .Build(), ct).ConfigureAwait(false);
        }

        return new(captured, succeeded, plan.RewardRow);
    }
}
