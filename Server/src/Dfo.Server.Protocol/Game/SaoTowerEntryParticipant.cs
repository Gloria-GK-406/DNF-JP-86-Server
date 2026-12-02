using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game;

/// <summary>Shows the selected character the SAO tower's current floor, when the tower has a status.</summary>
/// <remarks>
/// Only when the frames after the completion marker are sent; the status is read only then, outside any
/// transaction, as a read needs none.
/// </remarks>
internal sealed class SaoTowerEntryParticipant(ISaoTowerDomainService sao) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.Sao;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (context.SendsTrailingFrames && await sao.ReadStatusAsync(cancellationToken).ConfigureAwait(false) is { } progress)
            await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery([new SaoCurrentFloorNotification(progress)], []),
                cancellationToken).ConfigureAwait(false);
    }
}
