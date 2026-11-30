namespace Dfo.Server.Abstractions.Content;

public interface IEmblemDefinitionSource
{
    int? FindCompoundBooster(int grade, int count);
    ValueTask<int?> FindEmblemGradeAsync(int itemId, CancellationToken ct);
    ValueTask<int?> FindCollectorGradeAsync(int itemId, CancellationToken ct);
}
