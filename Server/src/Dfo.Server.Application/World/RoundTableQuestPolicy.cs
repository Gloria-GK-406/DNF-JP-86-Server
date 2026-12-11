using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record RoundTableQuestOptions(bool Enabled);

internal sealed class RoundTableQuestPolicy(RoundTableQuestOptions options, IContentGate gate,
    ICharacterQuestLogDomainService logs, IOnlineCharacterRuntimeDomainService online,
    ISelectedSessionDomainService sessions, TimeProvider clock)
{
    public bool Enabled => options.Enabled;

    public ValueTask<bool> IsOpenAsync(CancellationToken ct) => Enabled
        ? gate.IsAvailableAsync(GatedContent.Town(RoundTableDungeonRuleService.ResearchTown), clock.GetUtcNow(), ct)
        : ValueTask.FromResult(false);

    public static bool Owns(QuestDefinition quest) =>
        RoundTableQuestIds.Contains(quest.QuestId) &&
        quest.NpcIndex == (quest.QuestId == RoundTableQuestIds.Introduction
            ? RoundTableQuestIds.EntranceMerlin : RoundTableQuestIds.Arthur);

    public bool AtQuestNpc(CharacterId character, int questId) =>
        sessions.FindByCharacter(character) is { } session && AtQuestNpc(session, questId);

    private bool AtQuestNpc(SelectedSessionIdentity session, int questId)
    {
        var area = online.StandingOf(session)?.Area;
        return questId == RoundTableQuestIds.Introduction
            ? area is { TownId: 2, AreaId: 0 }
            : area is { TownId: RoundTableDungeonRuleService.ResearchTown, AreaId: RoundTableDungeonRuleService.RoundTableHall };
    }

    public async ValueTask<bool> HasClearedAsync(SelectedSessionIdentity session, int questId, CancellationToken ct) =>
        (await logs.LogOf(session.AccountId, session.CharacterId).ClearedAsync(ct).ConfigureAwait(false))
            .Any(cleared => cleared.QuestId == questId && cleared.Mark != 0);

    public async ValueTask<bool> CanShopAsync(SelectedSessionIdentity session, int npcId, CancellationToken ct)
    {
        var summons = RoundTableQuestIds.Summons.FirstOrDefault(quest => quest.NpcId == npcId);
        return summons is null || (AtQuestNpc(session, summons.QuestId)
            && await IsOpenAsync(ct).ConfigureAwait(false)
            && await HasClearedAsync(session, summons.QuestId, ct).ConfigureAwait(false));
    }

    // Both main shops sell the same limited 2016 items. Keep Arthur's existing counter
    // as the shared account limit when the research-room shop is also available.
    public static int PurchaseCounterNpc(int npcId, int itemId) =>
        npcId == RoundTableQuestIds.ResearchMerlin && itemId is >= 490002905 and <= 490002915
            ? RoundTableQuestIds.Arthur : npcId;
}
