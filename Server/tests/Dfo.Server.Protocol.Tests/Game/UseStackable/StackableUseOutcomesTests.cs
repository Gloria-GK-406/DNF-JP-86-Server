using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.UseStackable;

namespace Dfo.Server.Protocol.Tests.Game.UseStackable;

public sealed class StackableUseOutcomesTests
{
    private static readonly UseStackableResponse Reply = UseStackableResponse.Success(new(InventoryContainerType.Main, 3), 0, 1);

    [Fact]
    public void An_item_with_two_owners_fails_when_the_table_is_built()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new StackableUseParticipants([new FakeOwner([7, 8]), new FakeOwner([8])]));

        Assert.Contains("Item 8", failure.Message);
    }

    [Fact]
    public void An_item_reaches_its_owner_and_an_unowned_item_reaches_none()
    {
        var owner = new FakeOwner([7]);
        var table = new StackableUseParticipants([owner]);

        Assert.Same(owner, table.OwnerOf(7));
        Assert.Null(table.OwnerOf(9));
    }

    [Fact]
    public void An_outcome_presented_twice_fails_when_the_table_is_built()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new StackableUseOutcomes([new FakeFrames(), new FakeFrames()]));

        Assert.Contains(nameof(FakeOutcome), failure.Message);
    }

    [Fact]
    public void A_use_without_an_outcome_sends_the_standard_frames()
    {
        IGameServerMessage[] standard = [Reply];

        Assert.Same(standard, new StackableUseOutcomes([]).Compose(null, Reply, standard));
    }

    [Fact]
    public void An_outcome_is_presented_by_its_registered_frames()
    {
        var composed = new StackableUseOutcomes([new FakeFrames()]).Compose(new FakeOutcome(), Reply, []);

        Assert.Equal([Reply], composed);
    }

    [Fact]
    public void An_outcome_nobody_presents_fails_instead_of_dropping_its_frames()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new StackableUseOutcomes([]).Compose(new FakeOutcome(), Reply, []).ToArray());

        Assert.Contains(nameof(FakeOutcome), failure.Message);
    }

    private sealed record FakeOutcome : ItemUseOutcome;

    private sealed class FakeFrames : IStackableUseOutcomeFrames
    {
        public Type OutcomeType => typeof(FakeOutcome);

        public IEnumerable<IGameServerMessage> Compose(ItemUseOutcome outcome, UseStackableResponse response,
            IReadOnlyList<IGameServerMessage> standard) => [response];
    }

    private sealed class FakeOwner(IReadOnlyCollection<int> itemIds) : IStackableUseParticipant
    {
        public IReadOnlyCollection<int> ItemIds => itemIds;

        public ValueTask<ItemUseApplication> UseAsync(SelectedSessionIdentity session, BusinessSlot source, ItemReference item,
            IEffectFootprintRecorder footprint, CancellationToken ct) =>
            ValueTask.FromResult(new ItemUseApplication(ItemUsability.Allowed, item.ItemId, 0));
    }
}
