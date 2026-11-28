namespace Dfo.Server.Abstractions.Content;

public sealed record PaidCareerChangeTable(int MinimumLevel, int MaximumLevel, IReadOnlyList<int> Prices);

public interface IPaidCareerChangeContentSource
{
    PaidCareerChangeTable? Table { get; }
}
