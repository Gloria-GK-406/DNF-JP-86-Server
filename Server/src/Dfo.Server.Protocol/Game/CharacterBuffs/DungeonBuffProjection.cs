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
        var frames = ClearFrames(run, session.CharacterId);
        return frames.Count == 0
            ? ValueTask.CompletedTask
            : outbox.RegisterExplicitAsync(session.ConnectionId, new(frames, []), token);
    }

    /// <summary>What clears the dungeon buff the character carried in this run; empty when it carried none.</summary>
    /// <remarks>
    /// A guild dungeon's party buff goes with its buff list. A giant dragon card active at entry is removed, and
    /// shown again as a fresh card when the run has already drawn that same card as its clear card.
    /// </remarks>
    internal static IReadOnlyList<IGameServerMessage> ClearFrames(DungeonRunState run, CharacterId characterId)
    {
        if (run.Layout.Mode is DungeonRunMode.GuildDungeon { PartyBuffId: { } guildBuff })
            return [new CharacterBuffRemoved(guildBuff), new CharacterDungeonBuffs([])];
        if (ActiveGiantDragonCard(run, characterId) is { } card)
        {
            List<IGameServerMessage> frames = [new CharacterBuffRemoved(card)];
            if (run.ModeState is DungeonRunModeState.GiantDragon drawn && drawn.ClearCardId == card)
                frames.Add(new CharacterBuffAdded(card, State1: 0));
            return frames;
        }
        return [];
    }

    internal static IGameServerMessage? GiantDragonEntry(DungeonRunState run, CharacterId characterId) =>
        run.Layout.GiantDragonCardsAtEntry.TryGetValue(characterId, out var consumed)
            ? new CharacterBuffRemoved(consumed.Id) : null;

    internal static IReadOnlyList<IGameServerMessage> GiantDragonClear(DungeonRunState run, CharacterId characterId, int card)
    {
        List<IGameServerMessage> frames = [];
        if (ActiveGiantDragonCard(run, characterId) is { } active) frames.Add(new CharacterBuffRemoved(active));
        frames.Add(new CharacterBuffAdded(card, State1: 0));
        frames.Add(new GiantDragonClearCard(card));
        return frames;
    }

    internal static int? ActiveGiantDragonCard(DungeonRunState run, CharacterId characterId) =>
        run.Layout.GiantDragonCardsAtEntry.GetValueOrDefault(characterId).ActiveId;
}
