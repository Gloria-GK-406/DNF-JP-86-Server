using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed partial class IllusionTowerDomainServiceTests
{
    /// <summary>
    /// The tower writes the seat, and the participation its entry claims, to the activity store with the run itself:
    /// seen inside the entry, gone with an entry rolled back, and dropped when the last member leaves the run.
    /// </summary>
    [Fact]
    [Trait("Category", "Unit")]
    public async Task The_seat_is_in_the_activity_store_exactly_while_the_run_seats_the_character()
    {
        using var f = Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await f.Seed(65, 4183, 1);
            var tower = Tower(f);
            var activities = f.Services.GetRequiredService<CharacterActivityStore>();
            const CharacterActivity Held = CharacterActivity.IllusionTowerSeat | CharacterActivity.IllusionTowerDungeon;
            CharacterActivity Seated() => activities.ReadCharacter(f.Session.CharacterId, Held);

            await using (Scope(f).Begin())
            {
                Assert.NotNull((await Enter(f)).Run);
                Assert.Equal(Held, Seated());
            }
            Assert.Equal(CharacterActivity.None, Seated());

            var run = (await Enter(f)).Run!;
            Assert.Equal(Held, Seated());
            Assert.Equal(Held, activities.Read(f.Session, Held));

            await TestEffectFootprints.Run(run.Members.Select(member => member.Session),
                cap => tower.LeaveAsync(Context(run, f.Session), false, cap, default));
            Assert.Equal(CharacterActivity.None, Seated());
        });
    }
}
