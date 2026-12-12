using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Protocol.Game.QuestClearCoupon;

namespace Dfo.Server.Protocol.Tests.Game.QuestClearCoupon;

public sealed class QuestClearCouponActionsTests
{
    [Fact]
    public void A_code_owned_twice_fails_when_the_table_is_built()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new QuestClearCouponActions([new FakeAction("A", [5]), new FakeAction("B", [6, 5])]));

        Assert.Contains("action 5", failure.Message);
    }

    [Fact]
    public void An_item_claimed_twice_on_one_code_fails_when_the_table_is_built()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new QuestClearCouponActions([new FakeAction("A", [5], [9]), new FakeAction("B", [5], [9])]));

        Assert.Contains("Item 9", failure.Message);
    }

    [Fact]
    public void An_item_claim_wins_over_the_code_owner_and_only_for_its_items()
    {
        var owner = new FakeAction("Owner", [5]);
        var claim = new FakeAction("Claim", [5], [9]);
        var table = new QuestClearCouponActions([owner, claim]);

        Assert.Same(claim, table.OwnerOf(5, 9));
        Assert.Same(owner, table.OwnerOf(5, 8));
        Assert.Same(owner, table.OwnerOf(5, null));
        Assert.Same(owner, table.OwnerOf(5));
        Assert.Null(table.OwnerOf(6, 9));
        Assert.Equal([5u], table.RegisteredActions);
    }

    [Fact]
    public void A_code_with_only_item_claims_has_no_owner_before_the_item_is_read()
    {
        var table = new QuestClearCouponActions([new FakeAction("Claim", [5], [9])]);

        Assert.Null(table.OwnerOf(5));
        Assert.Null(table.OwnerOf(5, 8));
        Assert.Equal("Claim", table.OwnerOf(5, 9)!.Name);
    }

    private sealed class FakeAction(string name, uint[] actions, int[]? items = null) : IQuestClearCouponAction
    {
        public string Name => name;
        public IReadOnlyCollection<uint> Actions => actions;
        public IReadOnlyCollection<int> SourceItemIds => items ?? [];

        public ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint,
            CancellationToken ct) => throw new NotSupportedException();

        public ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
