using Dfo.Server.Abstractions.Events;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.PhoenixWeapon;

internal sealed class PhoenixStarterEntryParticipant(IPhoenixWeaponDomainService activity, TimeProvider clock) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.PhoenixStarterMail;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct) =>
        activity.SendStarterBoxOnEntryAsync(context.Session, clock.GetUtcNow(), ct);
}
