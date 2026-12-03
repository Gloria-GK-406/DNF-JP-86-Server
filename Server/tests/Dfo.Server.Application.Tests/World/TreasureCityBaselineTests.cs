using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

/// <summary>Characterizes the existing shared paths against a PVF that lists DGN4107.</summary>
public sealed class TreasureCityBaselineTests
{
    private const int DungeonId = 4107;
    private const int TicketId = 10004698;
    private static readonly CharacterId Character = new(71);
    private static readonly DungeonRunParticipant Player = new(new(1), Character, 0, true);
    private static readonly DungeonEntryContext Entry = new(DungeonId,
        DungeonEntryFacts.None with { Difficulty = DungeonDifficulty.Adventure }, 0, 0, [Player]);

    [SkippableFact]
    public async Task First_selection_refill_tops_up_once_and_uses_the_game_day()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var fixture = await CreateFixtureAsync();
            var beforeReset = new DateTimeOffset(2026, 12, 3, 5, 59, 0, TimeSpan.FromHours(8));
            var configuration = fixture.Services.GetRequiredService<IDailyRefillConfigurationDomainService>();
            var refill = fixture.Services.GetRequiredService<IDailyRefillDomainService>();
            var rule = Assert.Single(await configuration.EffectiveAsync(beforeReset, default), x => x.ItemId == TicketId);
            Assert.Equal(1, rule.Quantity);
            Assert.Equal(DailyRefillMode.RefillToTarget, rule.Mode);

            async Task<int> GrantAsync(DateTimeOffset at)
            {
                await using var tx = fixture.Scope.Begin();
                var result = await refill.ApplyDailyRefillAsync(Player.AccountId, Character, [rule], at, default);
                await tx.CommitAsync(default);
                return result.Grants.Sum(x => x.GrantedCount);
            }

            Assert.Equal(1, await GrantAsync(beforeReset));
            Assert.Equal(1, await TicketCountAsync(fixture));
            await using (var tx = fixture.Scope.Begin())
            {
                var ticketContainer = fixture.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>()
                    .GetStore(Character, BusinessInventoryStoreKind.Item).GetContainer(rule.Destination.Space, isDefault: true);
                var ticket = Assert.Single(await ticketContainer.GetAllAsync(default), x => x.ItemId == TicketId);
                var lifecycle = fixture.Services.GetRequiredService<IItemLifecycleDomainService>();
                await lifecycle.DeleteItemAsync(await ticketContainer.TakeAsync(ticket, 1, default), default);
                await tx.CommitAsync(default);
            }

            Assert.Equal(0, await GrantAsync(beforeReset));
            Assert.Equal(0, await TicketCountAsync(fixture));
            Assert.Equal(1, await GrantAsync(beforeReset.AddMinutes(1)));
            Assert.Equal(1, await TicketCountAsync(fixture));
            Assert.Equal(0, await GrantAsync(beforeReset.AddDays(1)));
            Assert.Equal(1, await TicketCountAsync(fixture));
        });
    }

    [SkippableFact]
    public async Task Shared_entry_checks_eligibility_and_debits_only_when_committed()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var fixture = await CreateFixtureAsync();
            var routes = fixture.Services.GetRequiredService<IDungeonEntryRoutingDomainService>();
            var grants = fixture.Services.GetRequiredService<IItemGrantDomainService>();
            var runs = fixture.Services.DungeonRuns();
            TestParties.EnsureEntryParty(runs, [Player]);

            async Task<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, bool commit = true)
            {
                await using var tx = fixture.Scope.Begin();
                var result = await routes.EnterAsync(entry, default);
                if (commit) await tx.CommitAsync(default);
                return result;
            }

            Assert.Equal(DungeonEntryFailure.MissingRequiredItem, (await EnterAsync(Entry)).Failure);
            await using (var tx = fixture.Scope.Begin())
            {
                await grants.GrantAllPersistentAsync(Character, TicketId, 2, default);
                await tx.CommitAsync(default);
            }
            var character = fixture.Services.GetRequiredService<ICharacterDomainService>().Get(Character);
            async Task SetLevelAsync(byte level)
            {
                await using var tx = fixture.Scope.Begin();
                await character.SetLevelAsync(level, default);
                await tx.CommitAsync(default);
            }

            await SetLevelAsync(26);
            Assert.Equal(DungeonEntryFailure.LevelTooLow, (await EnterAsync(Entry)).Failure);
            await SetLevelAsync(27);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite,
                (await EnterAsync(Entry with { PracticeMode = 1 })).Failure);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite,
                (await EnterAsync(Entry with { Participants = [Player, new(new(2), new(72), 1, false)] })).Failure);
            Assert.Equal(DungeonEntryFailure.DifficultyNotUnlocked,
                (await EnterAsync(Entry with { Facts = Entry.Facts with { Difficulty = DungeonDifficulty.Normal } })).Failure);
            Assert.Equal(2, await TicketCountAsync(fixture));

            var trial = await EnterAsync(Entry, commit: false);
            Assert.True(trial.Entry is not null, $"{trial.Failure}: {trial.Detail}");
            Assert.Null(runs.Find(Character));
            Assert.Equal(2, await TicketCountAsync(fixture));

            var accepted = await EnterAsync(Entry);
            Assert.Equal(DungeonRunKind.Ordinary, accepted.Entry!.Layout.Mode.Kind);
            Assert.Single(accepted.Entry.InventoryChanges);
            Assert.NotNull(runs.Find(Character));
            Assert.Equal(1, await TicketCountAsync(fixture));
            Assert.Equal(0, (await fixture.Services.GetRequiredService<ICharacterFatigueDomainService>()
                .BalanceOfAsync(Character, default)).Used);
            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, (await EnterAsync(Entry)).Failure);
            Assert.Equal(1, await TicketCountAsync(fixture));
        });
    }

    private static async Task<LearningFixture> CreateFixtureAsync()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var content = ContentArchive.CreateContentProvider();
        Skip.If(await content.GetRequiredService<IDungeonDefinitionSource>().GetAsync(DungeonId, default) is null,
            "This PVF does not register DGN4107.");
        var fixture = new LearningFixture(useArchive: true,
            configure: s => s.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path }));
        try
        {
            await fixture.SeedAsync();
            var services = fixture.Services;
            TestGameplay.Run(services, () => services.GetRequiredService<ICharacterContainerDomainService>().Register(Character,
                new PersistentItemContainer(ContainerId.ForCharacter(Character, InventoryContainerType.Main),
                    new(InventoryContainerType.Main, 0), services.GetRequiredService<IItemDomainStore>(), fixture.Scope,
                    services.GetRequiredService<IItemPlacementRuleService>(), services.GetRequiredService<IItemSlotRuleService>())));
            services.GetRequiredService<IIndependentDropRuleService>().Initialize();
            services.GetRequiredService<IExtraDropRuleService>().Initialize();
            services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
            services.GetRequiredService<IWorldDropRuleService>().Initialize();
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    private static async Task<int> TicketCountAsync(LearningFixture fixture) =>
        (await fixture.Services.GetRequiredService<ICharacterContainerDomainService>()
            .GetContainer(Character, InventoryContainerType.Main).GetAllAsync(default))
        .Where(x => x.ItemId == TicketId).Sum(x => x.Count);
}
