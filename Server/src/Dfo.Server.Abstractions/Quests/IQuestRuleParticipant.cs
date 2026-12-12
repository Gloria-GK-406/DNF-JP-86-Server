using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Quests;

/// <summary>
/// The special rules a managed event owns for one quest, registered by quest ID. The quest pipeline asks the
/// registered rule at each point it would otherwise name the event: whether the quest is offered, where it may be
/// taken, how a client report and a server fact move it, and whether handing it in is still allowed.
/// </summary>
/// <remarks>
/// A registered quest's objective is counted by the server. A client report the rule does not settle is answered
/// with the stored value, never moved by the client.
/// </remarks>
public interface IQuestRuleParticipant
{
    int QuestId { get; }

    /// <summary>Whether the quest is offered to this character now, in place of the catalog's NPC exposure.</summary>
    ValueTask<bool> IsOfferedAsync(CharacterId character, CancellationToken ct);

    /// <summary>Whether the character stands where the quest may be taken; the ordinary requirements still apply.</summary>
    ValueTask<bool> MayAcceptAsync(CharacterId character, CancellationToken ct);

    /// <summary>The answer to a client report this rule settles, or null to answer with the stored value.</summary>
    ValueTask<QuestAdvance?> ApplyClientReportAsync(AccountId account, IQuestLog log, byte selector, bool increment,
        bool isFresh, CancellationToken ct);

    /// <summary>The progress a server fact records for this quest, or null when the fact does not move it.</summary>
    ValueTask<QuestProgressChange?> ApplyFactAsync(IQuestLog log, QuestProgressFact fact, CancellationToken ct);

    /// <summary>Claims what handing the quest in uses up; false refuses the hand-in.</summary>
    ValueTask<bool> TryHandInAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
}
