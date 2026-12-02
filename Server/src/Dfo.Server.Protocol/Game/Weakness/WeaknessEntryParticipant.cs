using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.Weakness;

/// <summary>Shows the selected character its weakness, while it is in the world.</summary>
/// <remarks>Only when the frames after the completion marker are sent.</remarks>
internal sealed class WeaknessEntryParticipant(ISelectedSessionDomainService sessions, IWeaknessDomainService weakness)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.Weakness;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames) return ValueTask.CompletedTask;
        var session = context.Session;
        return sessions.IsInWorld(session)
            ? context.Frames.RegisterAsync(new WeaknessProjectionNotification(weakness.For(session.CharacterId).Value), cancellationToken)
            : ValueTask.CompletedTask;
    }
}
