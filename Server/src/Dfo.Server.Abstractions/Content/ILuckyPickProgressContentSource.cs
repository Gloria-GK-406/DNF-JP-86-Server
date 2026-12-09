namespace Dfo.Server.Abstractions.Content;

public interface ILuckyPickProgressContentSource
{
    /// <summary>Whether the paired client content has the activity's two-clear display thresholds.</summary>
    bool HasRecommendedClearMilestones { get; }
}
