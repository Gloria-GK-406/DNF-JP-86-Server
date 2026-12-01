using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.CharacterBuffs;

internal static class DungeonBuffProjection
{
    internal static ValueTask ActivateAsync(IGameCommandOutbox outbox, NetworkConnectionId connection, int buffId,
        CancellationToken token) =>
        outbox.RegisterExplicitAsync(connection, new(
            [new CharacterBuffAdded(buffId, State1: 0), new CharacterDungeonBuffs([buffId])], []), token);

    internal static ValueTask ClearAsync(IGameCommandOutbox outbox, ISelectedSessionDomainService sessions,
        SelectedSessionIdentity session, DungeonRunState? run, CancellationToken token)
    {
        if (run is null || !sessions.IsInWorld(session)) return ValueTask.CompletedTask;
        if (run.Layout.Mode is DungeonRunMode.GuildDungeon { PartyBuffId: { } guildBuff })
            return outbox.RegisterExplicitAsync(session.ConnectionId,
                new([new CharacterBuffRemoved(guildBuff), new CharacterDungeonBuffs([])], []), token);
        if (ActiveGiantDragonCard(run, session.CharacterId) is { } card)
        {
            List<IGameServerMessage> frames = [new CharacterBuffRemoved(card)];
            if (run.ModeState is DungeonRunModeState.GiantDragon drawn && drawn.ClearCardId == card)
                frames.Add(new CharacterBuffAdded(card, State1: 0));
            return outbox.RegisterExplicitAsync(session.ConnectionId, new(frames, []), token);
        }
        return ValueTask.CompletedTask;
    }

    internal static IGameServerMessage? GiantDragonEntry(DungeonRunState run, CharacterId characterId) =>
        run.Layout.GiantDragonCardsAtEntry.TryGetValue(characterId, out var consumed)
            ? new CharacterBuffRemoved(consumed) : null;

    internal static IReadOnlyList<IGameServerMessage> GiantDragonClear(DungeonRunState run, CharacterId characterId, int card)
    {
        List<IGameServerMessage> frames = [];
        if (ActiveGiantDragonCard(run, characterId) is { } active) frames.Add(new CharacterBuffRemoved(active));
        frames.Add(new CharacterBuffAdded(card, State1: 0));
        frames.Add(new GiantDragonClearCard(card));
        return frames;
    }

    internal static int? ActiveGiantDragonCard(DungeonRunState run, CharacterId characterId) =>
        run.Layout.Mode is DungeonRunMode.GiantDragon
        && run.Layout.GiantDragonCardsAtEntry.TryGetValue(characterId, out var id)
        && GiantDragonCard.TargetOf(id) == run.Layout.DungeonId ? id : null;
}
