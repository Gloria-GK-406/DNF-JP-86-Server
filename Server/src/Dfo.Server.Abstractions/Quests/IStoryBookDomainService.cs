using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Quests;

public interface IStoryBookDomainService
{
    ValueTask<IReadOnlyList<StoryBookChapter>> ReadAsync(AccountId account, CancellationToken ct);
    ValueTask<StoryBookOpening> PrepareAsync(SelectedSessionIdentity session, BusinessSlot slot,
        int chapter, DateTimeOffset at, CancellationToken ct);
    void Arm(SelectedSessionIdentity session, StoryBookOpening opening);
    ValueTask<StoryBookAcceptance> AcceptAsync(SelectedSessionIdentity session, ushort chapter,
        DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct);
    void Disarm(SelectedSessionIdentity session);
    ValueTask<bool> IsChapterAsync(int questId, CancellationToken ct);
}

public sealed record StoryBookOpening(int Chapter, BusinessSlot Slot, ItemIdentity? ItemUid);
public sealed record StoryBookAcceptance(OpeningInventoryReceipt? Inventory, uint InitialTrigger, QuestAcceptanceRefusal? Refusal = null)
{
    public static StoryBookAcceptance Refuse(QuestAcceptanceRefusal reason) => new(null, 0, reason);
}
