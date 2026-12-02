using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Trade;
using TownWorld = Dfo.Server.Application.Tests.Sessions.TownAdmissionCharacterizationWorld;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// A trade that a side's move has ended is still a trade until something closes it: its owner still finds it, so an
/// accepted one keeps refusing a career change on both sides, through the composed application, and its close lets go.
/// </summary>
[Trait("Category", "Unit")]
public sealed class EndedTradeCareerChangeTests
{
    [Fact]
    public async Task An_accepted_trade_a_move_has_ended_refuses_a_career_change_until_it_is_closed()
    {
        using var world = new TownWorld();
        var (inviter, invitee) = (world.Join(), world.Join());
        var trade = world.Trade(inviter, invitee, accepted: true);
        var trades = world.Get<IPlayerTradeDomainService>();

        // What a town area change does to the side that moved; the expiry sweep has not closed the trade yet.
        world.Run(() =>
        {
            trades.Invalidate(invitee);
            return 0;
        });
        Assert.False(world.Run(() => trades.IsUsable(trade)));
        Assert.Same(trade, world.Run(() => trades.Find(inviter)));
        Assert.Equal(CareerChangeStatus.Trading, await world.ChangeCareer(inviter));
        Assert.Equal(CareerChangeStatus.Trading, await world.ChangeCareer(invitee));

        Assert.True(world.Run(() => trades.Close(trade)));
        Assert.Equal(CareerChangeStatus.Unadvanced, await world.ChangeCareer(inviter));
        Assert.Equal(CareerChangeStatus.Unadvanced, await world.ChangeCareer(invitee));
    }
}
