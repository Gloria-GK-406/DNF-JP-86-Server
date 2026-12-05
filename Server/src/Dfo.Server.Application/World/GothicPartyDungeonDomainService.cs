using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using static Dfo.Server.Abstractions.World.GothicPartyEntrance;

namespace Dfo.Server.Application.World;

internal sealed class GothicPartyEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(EventId, "gothic-party-entrance",
        new(0, "permanent", false, "哥特萝莉派对", "哥特萝莉派对",
            "前往暗黑城活动大厅挑战，通关获得少女心。", "", "", DateTimeOffset.UnixEpoch,
            new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ScheduledTargets = new() { Dungeons = new(80, [GothicPartyDungeonDomainService.DungeonId]) },
    };

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];
}

internal sealed record GothicPartySettings(int OpeningMinutes, int ClearHearts)
{
    public int OpeningMinutes { get; } = OpeningMinutes is >= 1 and <= 60
        ? OpeningMinutes : throw new ArgumentOutOfRangeException(nameof(OpeningMinutes));
    public int ClearHearts { get; } = ClearHearts is >= 1 and <= 100
        ? ClearHearts : throw new ArgumentOutOfRangeException(nameof(ClearHearts));
}

internal sealed class GothicPartyRuleService(ITownDefinitionSource towns, IDungeonRoomActorSource actors)
{
    public static TownNpcPlacement EntranceNpc { get; } = new(TownId, NpcAreaId,
        new(1245, 145) { NpcId = NpcId }, FacesLeft: true);

    private const int ApcRoom = 25547;
    private const int WorldMap = 114;

    public async ValueTask<bool> IsCandidateAvailableAsync(CancellationToken ct)
    {
        var town = await towns.GetAsync(GothicPartyEntrance.TownId, ct).ConfigureAwait(false);
        if (town?.AreaAt(AreaId) is not { Kind: TownAreaKind.DungeonGate, Operand1: WorldMap } hall
            || town.AreaAt(NpcAreaId) is not { } plaza)
            return false;
        var hallMap = await towns.GetMapGeometryAsync(hall.MapPath, ct).ConfigureAwait(false);
        var plazaMap = await towns.GetMapGeometryAsync(plaza.MapPath, ct).ConfigureAwait(false);
        return hallMap?.NpcPositions is { } hallNpcs
            && hallNpcs.Any(pos => pos.NpcId == HallGuideNpcId) && hallNpcs.All(pos => pos.NpcId != NpcId)
            && plazaMap?.NpcPositions is { } plazaNpcs && plazaNpcs.All(pos => pos.NpcId != NpcId)
            && (await actors.GetAsync(ApcRoom, ct).ConfigureAwait(false))
                .Count(actor => actor is { IsHostile: true, Declaration.Source: DungeonActorSpawnSource.AiCharacter }) == 4;
    }
}

internal sealed class GothicPartyDungeonDomainService(GothicPartySettings settings,
    IEventManagementDomainService events, TimeProvider clock, IDailyResetRuleService daily, IUsageQuotaDomainService quotas,
    GothicPartyRuleService rules, ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService online,
    ICharacterDomainService characters, IDungeonAdmissionDomainService admission, IDungeonStructureRuleService layouts,
    IDungeonVisitDomainService visits, IItemDeliveryDomainService items)
    : IGothicPartyDungeonDomainService, IDungeonBossClearHook
{
    internal const int DungeonId = 3706;
    internal const int Captain = 64846;
    internal const int Goblin = 64845;
    private const int Stone = 64852;
    private const int Heart = 10005031;
    private const int DailyEntries = 3;
    private const DungeonDifficulty Difficulty = DungeonDifficulty.Tier2;

    public DungeonRunKind Kind => DungeonRunKind.GothicParty;

    public async ValueTask<GothicPartyQuotaSnapshot> ReadQuotaAtAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        var quota = await quotas.ReadAsync(character, UsageQuotaKey.GothicParty(daily.PeriodDay(at)), ct).ConfigureAwait(false);
        return new(DungeonId, checked((byte)(DailyEntries - Math.Clamp(quota?.UsedCount ?? 0, 0, DailyEntries))));
    }

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (context.DungeonId != DungeonId || context.RequestMode != 0 || context.PracticeMode != 0
            || context.MirrorQuestId is not null || context.Facts.Intent.Kind != DungeonEntryIntentKind.Interactive
            || context.Participants.Count is < 1 or > 4)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        var now = clock.GetUtcNow();
        if (now.ToOffset(IDailyResetRuleService.BusinessOffset).Minute >= settings.OpeningMinutes
            || !await events.IsOpenAsync<GothicPartyEntranceEvent>(now, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        if (context.Facts.Difficulty != Difficulty)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);

        foreach (var member in context.Participants)
        {
            if (!sessions.TryGetInWorld(member.CharacterId, out var selected) || selected.AccountId != member.AccountId
                || online.PositionOf(selected) is not { TownId: GothicPartyEntrance.TownId, AreaId: GothicPartyEntrance.AreaId })
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
        }

        if (!await rules.IsCandidateAvailableAsync(ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, "Gothic Party requires the candidate PVF.");

        return await admission.ExecuteAsync(context, new()
        {
            RequireMinimumLevel = true,
            EnforceOrdinaryDifficulty = false,
            ConsumesFatigue = false,
            Quota = new(UsageQuotaFamily.GothicParty, daily.PeriodDay(now), DailyEntries),
        }, async (receipt, token) =>
        {
            byte level = 0;
            foreach (var permit in receipt.Permits)
            {
                var member = permit.Participant;
                var progress = await characters.Get(member.CharacterId).ProgressAsync(token).ConfigureAwait(false);
                if (progress is null) return new(null, DungeonEntryFailure.LevelTooLow, member.Slot);
                level = Math.Max(level, progress.Level);
            }

            return await visits.ResolveAndEnterAsync(layouts, context.Participants, DungeonId, context.Facts, receipt,
                layout => layout with
                {
                    Mode = new DungeonRunMode.GothicParty(settings.ClearHearts),
                    RequiredCombatantCodes = [Stone],
                    ChampionRates = null,
                    FixedMonsterLevel = level,
                    ConsumesFatigue = false,
                }, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask CompleteClearAsync(DungeonActorDeathClaim death,
        IReadOnlyList<SelectedSessionIdentity> participants, CancellationToken ct)
    {
        if (death.Run.Layout.Mode is not DungeonRunMode.GothicParty plan)
            throw new InvalidOperationException("Gothic Party clear requires an admitted Gothic Party run.");

        foreach (var player in participants)
            await items.DeliverAsync(player.AccountId, player.CharacterId, [new(Heart, plan.ClearHearts)],
                "哥特萝莉派对通关奖励", ct, ItemDeliveryMode.MailOnly).ConfigureAwait(false);
    }
}
