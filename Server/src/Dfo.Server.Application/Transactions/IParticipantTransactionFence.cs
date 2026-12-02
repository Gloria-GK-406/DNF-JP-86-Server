namespace Dfo.Server.Application.Transactions;

/// <summary>Refuses new transactions to the lifecycle participants a coordinator is calling.</summary>
/// <remarks>
/// The one view of <see cref="DomainTransactionScope"/> that a coordinator outside this assembly is given, such as
/// the protocol's session entry: it can fence its participants off, but neither open nor reach a transaction
/// through it. It is still a boundary in the sense of the participant guards, so no participant may hold it.
/// </remarks>
public interface IParticipantTransactionFence
{
    /// <summary>Refuses opening a transaction on this flow until the returned mark is disposed.</summary>
    IDisposable ForbidParticipantTransactions();
}
