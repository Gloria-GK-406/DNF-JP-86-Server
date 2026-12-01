using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.SecretShop;

using Dfo.Server.Protocol.Game.DungeonClear;
namespace Dfo.Server.Protocol.Game;
internal static class DungeonClearCommandProjection
{
    internal static async ValueTask<int> DeliverAsync(ISelectedSessionDomainService selectedSessions, IDungeonRunQueryDomainService runs,
        IReadOnlyList<SelectedSessionIdentity> candidates, IQuestQueryDomainService quests,
        IGameCommandOutbox outbox,
        SelectedSessionIdentity requester, DungeonClearChange change, CancellationToken cancellationToken, bool raidSettling = false)
    {
        ArgumentNullException.ThrowIfNull(requester);
        ArgumentNullException.ThrowIfNull(change);
        var recipients = change.Recipients.ToHashSet();
        var targets = candidates
            .Where(frozen => recipients.Contains(frozen.CharacterId))
            .Where(frozen => selectedSessions.IsInWorld(frozen))
            .Where(frozen => runs.Find(frozen.CharacterId) is { } run
                && run.RunId == change.RunId)
            .ToArray();
        if (targets.Length == 0)
            return 0;

        var projected = new List<GameExplicitMessageTarget>();
        foreach (var target in targets)
        {
            var run = runs.Find(target.CharacterId);
            List<IGameServerMessage> frames = run?.Layout.Mode is DungeonRunMode.DarkElfRuins
                ? [.. Dfo.Server.Protocol.Game.DarkElfRuins.RuinsProjection.ClearPreamble(run)]
                : raidSettling && run?.Layout.Mode is DungeonRunMode.AntonRaid ? [] : [new EnableClearDungeonNotification()];
            if (run?.Layout.Mode is not (DungeonRunMode.DarkElfRuins or DungeonRunMode.AntonRaid))
            {
                var shop = run?.SecretShop;
                frames.Add(new SecretShopNpcNotification(shop?.NpcId ?? GameProtocol.SecretShopNpcId));
                if (shop is not null)
                    frames.Add(new SecretShopItemsNotification([.. shop.Items.Where(item => item.RemainingCount > 0)]));
            }
            if (change.HellInterest is { } interest)
                frames.Add(new HellPartyInterestNotification(interest));
            if (change.AncientGateInterest is { } gateInterest)
                frames.Add(new AncientGateInterestNotification(gateInterest));
            if (quests.IsCycleClear(run))
            {
                // The map-clear subscriber is asynchronous. Resynchronize an already-ready
                // task after the kill frames, which may contain an older trigger snapshot.
                {
                    var accepted = await quests.ReadAcceptedAsync(target.AccountId, target.CharacterId,
                        cancellationToken).ConfigureAwait(false);
                    if (quests.CanSubmitCycleQuest(run, accepted))
                        frames.Add(CycleQuestRechallengeProjection.Progress(accepted));
                }
                frames.Add(CycleQuestRechallengeProjection.Check());
            }
            // A read above may yield across logout, connection replacement, or a new run.
            if (selectedSessions.IsInWorld(target)
                && runs.Find(target.CharacterId)?.RunId == change.RunId && frames.Count != 0)
                projected.Add(new(target.ConnectionId, frames));
        }
        if (projected.Count == 0)
            return 0;
        var required = projected.FirstOrDefault(target => target.ConnectionId == requester.ConnectionId)
            ?.OrderedMessages ?? [];
        var secondary = projected.Where(target => target.ConnectionId != requester.ConnectionId).ToArray();
        await outbox.RegisterExplicitAsync(
            requester.ConnectionId,
            new GameExplicitMessageDelivery(required, secondary),
            cancellationToken).ConfigureAwait(false);
        return projected.Count;
    }
}
