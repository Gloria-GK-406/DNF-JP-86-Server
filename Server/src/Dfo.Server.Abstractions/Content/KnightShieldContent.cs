namespace Dfo.Server.Abstractions.Content;

public sealed record KnightShieldDefinition(int ItemId, int GrowType, int RequiredLevel, int ClearQuestId);

public interface IKnightShieldDefinitionSource
{
    ValueTask<IReadOnlyDictionary<int, KnightShieldDefinition>> GetAsync(CancellationToken cancellationToken);
}
