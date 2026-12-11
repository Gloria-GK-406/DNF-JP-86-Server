namespace Dfo.Server.Abstractions.Characters;

/// <summary>The effective consumption policy; no source identity or activation state escapes this query.</summary>
public interface IFatigueConsumptionQuery
{
    ValueTask<bool> ShouldConsumeAsync(CancellationToken cancellationToken);
}

/// <summary>A source that suspends fatigue consumption while it is in force; fatigue is consumed when none is.</summary>
public interface IFatigueConsumptionWaiver
{
    ValueTask<bool> WaivesAsync(DateTimeOffset at, CancellationToken ct);
}
