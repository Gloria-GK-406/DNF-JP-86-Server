using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

/// <summary>Removes the selected character's expired items before anything reads them.</summary>
/// <remarks>
/// The cleanup is also where the selection learns that the account no longer owns the character: that is refused.
/// An ordinary cleanup error yields the same rejection pair. The coordinator registers it only after rollback
/// and only when the refusal is the request's single failure.
/// </remarks>
internal sealed class ExpiredItemsEntryParticipant(IExpiredCharacterItemCleanupDomainService expiredItems) : ISessionEntryParticipant
{
    /// <summary>The rejection the client is sent when the cleanup refuses or fails.</summary>
    internal const byte RejectionCode = 0x02;

    internal const string RejectionNotice = "Character entry failed. Please log in again.";

    public SessionEntrySlot Slot => SessionEntrySlots.ExpiredItems;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var session = context.Session;
        bool owned;
        try
        {
            owned = (await expiredItems.CleanupAsync(session.AccountId, session.CharacterId, cancellationToken)
                .ConfigureAwait(false)).Owned;
        }
        catch (Exception error) when (SessionEntryFailures.CanUseFallback(error))
        {
            context.Refuse(new SessionEntryRefusal(RejectionCode, RejectionNotice,
                new InvalidOperationException("Expired-item cleanup failed.", error)));
            return;
        }

        if (!owned)
            context.Refuse(new SessionEntryRefusal(RejectionCode, RejectionNotice,
                new InvalidOperationException("Selected character is no longer owned by the account during expired-item cleanup.")));
    }
}
