using System.Collections.Frozen;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Data.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Quests;

/// <summary>The registered quest rules, by quest ID.</summary>
public sealed class QuestRuleParticipants
{
    private readonly FrozenDictionary<int, IQuestRuleParticipant> byQuest;

    public QuestRuleParticipants(IEnumerable<IQuestRuleParticipant> participants)
    {
        var registered = new Dictionary<int, IQuestRuleParticipant>();
        foreach (var participant in participants)
            if (!registered.TryAdd(participant.QuestId, participant))
                throw new InvalidOperationException($"Quest {participant.QuestId} has more than one registered rule.");
        byQuest = registered.ToFrozenDictionary();
    }

    public IEnumerable<IQuestRuleParticipant> All => byQuest.Values;

    public IQuestRuleParticipant? Find(int questId) => byQuest.GetValueOrDefault(questId);

    /// <summary>
    /// Whether each registered quest is offered to the character now. Every registered quest is present, so a
    /// subject without a character still keeps them out of the catalog's ordinary exposure.
    /// </summary>
    public async ValueTask<IReadOnlyDictionary<int, bool>> OffersAsync(CharacterId? character, CancellationToken ct)
    {
        var offers = new Dictionary<int, bool>(byQuest.Count);
        foreach (var (questId, participant) in byQuest)
            offers[questId] = character is { } subject
                && await participant.IsOfferedAsync(subject, ct).ConfigureAwait(false);
        return offers;
    }
}

internal static class QuestRuleRegistration
{
    internal static IServiceCollection AddQuestRule<TParticipant>(this IServiceCollection services)
        where TParticipant : class, IQuestRuleParticipant
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IQuestRuleParticipant, TParticipant>());
        return services;
    }
}
