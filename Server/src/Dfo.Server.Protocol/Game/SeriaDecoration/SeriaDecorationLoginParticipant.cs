using Dfo.Server.Abstractions.Events;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.SeriaDecoration;

internal sealed class SeriaDecorationLoginParticipant(ISeriaDecorationDomainService decoration) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.SeriaDecorationLogin;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
        decoration.IssueLoginMaterialAsync(context.Session, cancellationToken);
}
