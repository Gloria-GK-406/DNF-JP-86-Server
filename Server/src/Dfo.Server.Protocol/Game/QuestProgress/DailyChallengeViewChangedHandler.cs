using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.QuestProgress;

internal sealed class DailyChallengeViewChangedHandler(ISelectedSessionDomainService sessions,
    ICharacterEntryStateDomainService entries, IDailyChallengeDomainService challenges)
    : INotificationHandler<DailyChallengeViewChanged>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        DailyChallengeViewChanged notification, CancellationToken ct)
    {
        var character = notification.Character;
        if (recipient.CharacterId != character || !sessions.TryGetInWorld(character, out var session)
            || session.ConnectionId != recipient.ConnectionId
            || !await challenges.IsCurrentAsync(character, notification.Period, ct).ConfigureAwait(false)) return [];
        var entry = await entries.LoadAsync(session.AccountId, character, ct).ConfigureAwait(false);
        if (!sessions.IsInWorld(session)
            || !await challenges.IsCurrentAsync(character, notification.Period, ct).ConfigureAwait(false)) return [];
        var frames = new List<IServerNetworkMessage>();
        if (notification.QuestVisibilityChanged) frames.Add(new QuestVisibilityMessage(entry.Quests.VisibilityFlags));
        frames.Add(new DailyChallengeStateMessage(entry.Progression));
        if (notification.DungeonClear is not { } run) return frames;
        // The A21 handler reads one opaque word. Keep it stable within the same run.
        var hash = 2166136261u;
        foreach (var value in run.ToByteArray())
            hash = unchecked((hash ^ value) * 16777619u);
        frames.Add(new DailyChallengeClearMessage(hash));
        return frames;
    }
}
