using System.Collections.Frozen;
using Dfo.Server.Abstractions.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.World;

/// <summary>The registered town access rules by town ID; a town registered twice fails composition.</summary>
internal sealed class TownAccessRuleTable(IEnumerable<TownAccessRules> rules)
{
    private readonly FrozenDictionary<int, TownAccessRules> byTown = Index(rules, rule => rule.TownId, "access rules");

    public static TownAccessRuleTable None { get; } = new([]);

    public IEnumerable<int> Towns => byTown.Keys;

    public TownAccessRules? Find(int townId) => byTown.GetValueOrDefault(townId);

    internal static FrozenDictionary<int, T> Index<T>(IEnumerable<T> values, Func<T, byte> townOf, string what)
        where T : class
    {
        var byTown = new Dictionary<int, T>();
        foreach (var value in values)
            if (!byTown.TryAdd(townOf(value), value))
                throw new InvalidOperationException($"Town {townOf(value)} has two {what}.");
        return byTown.ToFrozenDictionary();
    }
}

/// <summary>The registered town access participants by town ID, each with its rules.</summary>
internal sealed class TownAccessParticipants
{
    private readonly FrozenDictionary<int, ITownAccessParticipant> byTown;

    public TownAccessParticipants(IEnumerable<ITownAccessParticipant> participants, TownAccessRuleTable rules)
    {
        byTown = TownAccessRuleTable.Index(participants, participant => participant.TownId, "access participants");
        if (byTown.Keys.Order().SequenceEqual(rules.Towns.Order()) is false)
            throw new InvalidOperationException("Every town access participant is registered with its rules, and only those.");
    }

    public ITownAccessParticipant? Find(int townId) => byTown.GetValueOrDefault(townId);
}

internal static class TownAccessRegistration
{
    /// <summary>Registers a town's access participant together with its fixed rules.</summary>
    internal static IServiceCollection AddTownAccess<TParticipant>(this IServiceCollection services, TownAccessRules rules)
        where TParticipant : class, ITownAccessParticipant
    {
        services.AddSingleton(rules);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ITownAccessParticipant, TParticipant>());
        return services;
    }
}
