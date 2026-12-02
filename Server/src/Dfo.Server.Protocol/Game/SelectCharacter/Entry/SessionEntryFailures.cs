using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Transactions;

namespace Dfo.Server.Protocol.Game.SelectCharacter.Entry;

/// <summary>Which thrown failures entry participants and tolerant slots may handle locally.</summary>
internal static class SessionEntryFailures
{
    public static bool CanUseFallback(Exception error) => error is not OperationCanceledException
        && !TransactionOutcomeUncertainException.Contains(error)
        && !ParticipantBoundaryException.Contains(error);
}
