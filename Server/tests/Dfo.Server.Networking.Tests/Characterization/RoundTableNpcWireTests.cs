using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class RoundTableNpcWireTests
{
    private const int RoundTableEventId = 10001;
    // EVENT_INFO identity 10001, zero reserved field, empty notices, no detail fields.
    private static readonly byte[] MerlinEvent = Convert.FromHexString("112700000000000000000000000000");

    [PvfFact]
    public async Task Round_table_updates_event_information_without_dynamically_placing_Merlin()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?>
            {
                // Keep a stale lab setting to verify that it cannot restore the duplicate placement.
                ["RoundTable:EnableTownNpc"] = "true",
            },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var events = server.Services.GetRequiredService<IEventService>();
        var revision = 0L;
        Task ChangeAsync(EventChange change) =>
            TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change with { ExpectedRevision = revision },
                    "merlin-wire-test", CharacterizationHost.Now, ct);
                revision = result.Entries.Single(entry => entry.EventId == RoundTableEventId).Revision;
                await events.EnqueueAsync(new ManagedEventConfigurationChanged(RoundTableEventId, revision), ct);
                return result;
            }));

        Task SetAsync(string action) => ChangeAsync(new(RoundTableEventId, revision, action));
        await ChangeAsync(new(RoundTableEventId, revision, "configure", Title: "Round Table", ShortName: "Round Table",
            Description: "", StartNotice: "", EndNotice: "",
            StartsAt: CharacterizationHost.Now.AddDays(-1), EndsAt: CharacterizationHost.Now.AddDays(1)));
        // Select an existing inn and skip the new character tutorial in this test's private database.
        using var player = await server.EnterWorldAsync("merlin", "round-table-npc", "MerlinTest", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET level=50, tutorial_completed=1, last_inn_town_id=2", ct));
        Assert.False(HasMerlinEvent(Assert.Single(player.Frames, IsEventInfo)));

        await RefreshAsync("enable", expectedOpen: true);
        await RefreshAsync("disable", expectedOpen: false);
        await RefreshAsync("enable", expectedOpen: true);
        Assert.DoesNotContain(player.Frames, frame => frame.Is(0, 0x027F)
            && Encoding.ASCII.GetString(frame.Body[5..]).Contains("[npc]20158 ", StringComparison.Ordinal));

        async Task RefreshAsync(string action, bool expectedOpen)
        {
            var before = player.Frames.Count();
            await SetAsync(action);
            await player.ReadUntilAsync(frame => IsEventInfo(frame) && HasMerlinEvent(frame) == expectedOpen, ct);
            await player.FenceAsync(ct);
            Assert.Contains(player.Frames.Skip(before), frame => IsEventInfo(frame) && HasMerlinEvent(frame) == expectedOpen);
        }
    }

    private static bool IsEventInfo(WireFrame frame) => frame.Is(0, 0x006C);
    private static bool HasMerlinEvent(WireFrame frame) => frame.Body.IndexOf(MerlinEvent) >= 0;
}
