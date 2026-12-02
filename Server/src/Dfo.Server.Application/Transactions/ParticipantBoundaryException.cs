namespace Dfo.Server.Application.Transactions;

/// <summary>A lifecycle participant attempted an operation outside the coordinator's boundary.</summary>
public abstract class ParticipantBoundaryException : InvalidOperationException
{
    private protected ParticipantBoundaryException(string message) : base(message) { }

    public static bool Contains(Exception error) => error is ParticipantBoundaryException
        || error is AggregateException aggregate && aggregate.InnerExceptions.Any(Contains)
        || error.InnerException is { } cause && Contains(cause);
}

/// <summary>A lifecycle participant attempted to open a transaction.</summary>
public sealed class ParticipantTransactionFenceException()
    : ParticipantBoundaryException("A lifecycle participant cannot open a transaction.");

/// <summary>A lifecycle participant used a context outside the capabilities or lifetime of its slot.</summary>
public sealed class ParticipantContextException(string message) : ParticipantBoundaryException(message);
