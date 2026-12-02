using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

/// <summary>Removes the selected character's expired items before anything reads them.</summary>
/// <remarks>
/// The cleanup is also where the selection learns that the account no longer owns the character: that is refused.
/// So is a cleanup that throws anything but a cancellation or an uncertain outcome -- the selection has always
/// answered it with the same rejection pair. Whether a refusal is answered at all is the selection's to decide once
/// the stage has rolled back: only a refusal that is the request's one failure is, never one that a failing storage
/// rollback joined.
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
        catch (Exception error) when (error is not OperationCanceledException
            && !TransactionOutcomeUncertainException.Contains(error))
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
