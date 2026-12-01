using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Quests;

public interface IStoryBookDomainService
{
    ValueTask<IReadOnlyList<StoryBookChapter>> ReadAsync(AccountId account, CancellationToken ct);
    ValueTask<OpeningInventoryReceipt> OpenAsync(SelectedSessionIdentity session, BusinessSlot slot,
        int chapter, DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct);
    ValueTask<bool> IsChapterAsync(int questId, CancellationToken ct);
}
