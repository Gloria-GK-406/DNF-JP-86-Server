using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.TitleBook;

/// <summary>Prepares the selected character's title books, after its achievements were prepared.</summary>
internal sealed class TitleBookEntryParticipant(ITitleBookDomainService titles) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.TitlePreparation;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
        titles.PrepareAsync(context.Character.Identity.CharacterId, cancellationToken);
}
