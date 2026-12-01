using Dfo.Server.Abstractions.Chat;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Chat;

namespace Dfo.Server.Application.Chat;

/// <summary>Every conversation window the leaving session had open closes with it.</summary>
/// <remarks>
/// Whom to tell is asked as the conversations end, while the sessions the other members opened their windows on can
/// still be compared: a member who has since moved to another session has no window to close.
/// </remarks>
internal sealed class ConversationDepartureParticipant(IChatConversationDomainService conversations, ISelectedSessionDomainService sessions)
    : ISessionDepartureParticipant, ISessionDepartureAction
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.Conversation;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(this);

    public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
    {
        ChatConversationDeparture[] told = [.. conversations.EndAllOf(context.Session).Where(departure =>
            sessions.TryGetInWorld(departure.Remaining.CharacterId, out var remaining) && remaining == departure.Remaining.Session)];
        if (told.Length > 0) context.Notify(new ConversationDepartureNotice(told));
        return ValueTask.CompletedTask;
    }
}
