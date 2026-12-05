using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.QuestProgress;

internal static class AvailableQuestProjection
{
    public static async ValueTask<AvailableQuestListMessage> ReadAsync(ICharacterDomainService characters,
        IQuestQueryDomainService quests, SelectedSessionIdentity session, CancellationToken ct)
    {
        var progress = await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false)
            ?? throw new InvalidDataException("Character progression is unavailable.");
        var offers = await quests.ReadAvailableAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
        return new AvailableQuestListMessage(progress.Level, offers);
    }
}
