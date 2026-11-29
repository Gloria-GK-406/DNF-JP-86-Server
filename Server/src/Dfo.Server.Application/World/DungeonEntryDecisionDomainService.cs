using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

/// <summary>Chooses the entry path before its admission and random-hell checks run.</summary>
public sealed class DungeonEntryDecisionDomainService(IHellDungeonEntryRuleService hellRules) : IDungeonEntryDecisionDomainService
{
    public DungeonEntryKind ResolveEntryKind(DungeonEntryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.RequestMode == 1)
            return DungeonEntryKind.ManualHell;
        return hellRules.CanConsiderRandomEntry(context.DungeonId, context.RequestMode, context.PracticeMode,
            context.Participants.Count) ? DungeonEntryKind.RandomHell : DungeonEntryKind.Normal;
    }
}
