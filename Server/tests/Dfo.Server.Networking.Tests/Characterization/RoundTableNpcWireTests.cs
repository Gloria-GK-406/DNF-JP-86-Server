using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class RoundTableNpcWireTests
{
    private const int RoundTableEventId = 10001;
    private const string MerlinPlacement = "[map]2 0[/map][npc]20158 `left` 582 160 0[/npc]";
    // EVENT_INFO identity 10001, zero reserved field, empty notices, no detail fields.
    private static readonly byte[] MerlinEvent = Convert.FromHexString("112700000000000000000000000000");

    [PvfFact]
    public async Task Round_table_uses_dynamic_placement_only_with_the_matching_content()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var expectDynamic = Environment.GetEnvironmentVariable("DFO_TEST_ROUND_TABLE_DYNAMIC") == "1";
        var expectIntro = expectDynamic || Environment.GetEnvironmentVariable("DFO_TEST_ROUND_TABLE_QUESTS") == "1";
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?>
            {
                ["RoundTable:EnableTownNpc"] = "true",
                ["RoundTable:EnableQuests"] = "true",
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
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(50);
        // Select an existing inn and skip the new character tutorial in this test's private database.
        using var player = await server.EnterWorldAsync("merlin", "round-table-npc", "MerlinTest", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=50, exp={experience}, tutorial_completed=1, last_inn_town_id=2", ct));
        Assert.False(HasMerlinEvent(Assert.Single(player.Frames, IsEventInfo)));
        Assert.Equal(expectDynamic ? [2] : Array.Empty<int>(), ReadMerlinOperations(player.Frames));
        Assert.DoesNotContain(player.Frames, frame => frame.Is(0, 0x0015) && HasIntroduction(frame));

        await RefreshAsync("enable", expectedOpen: true);
        await RefreshAsync("disable", expectedOpen: false);
        await RefreshAsync("enable", expectedOpen: true);
        async Task RefreshAsync(string action, bool expectedOpen)
        {
            var before = player.Frames.Count();
            await SetAsync(action);
            await player.ReadUntilAsync(frame => IsEventInfo(frame) && HasMerlinEvent(frame) == expectedOpen, ct);
            if (expectDynamic)
                await player.ReadUntilAsync(frame => IsMerlinPlacement(frame) && frame.Body[0] == (expectedOpen ? 1 : 2), ct);
            var offers = await player.ReadUntilAsync(frame => frame.Is(0, 0x0015), ct);
            await player.FenceAsync(ct);
            Assert.Equal((byte)50, offers.Body[0]);
            Assert.Equal(expectedOpen && expectIntro, HasIntroduction(offers));
            var refresh = player.Frames.Skip(before);
            Assert.Contains(refresh, frame => IsEventInfo(frame) && HasMerlinEvent(frame) == expectedOpen);
            Assert.Equal(expectDynamic ? expectedOpen ? [2, 1] : [2] : Array.Empty<int>(), ReadMerlinOperations(refresh));
        }
    }

    private static bool IsEventInfo(WireFrame frame) => frame.Is(0, 0x006C);
    private static bool HasMerlinEvent(WireFrame frame) => frame.Body.IndexOf(MerlinEvent) >= 0;

    private static bool HasIntroduction(WireFrame frame)
    {
        var count = BinaryPrimitives.ReadUInt16LittleEndian(frame.Body[1..]);
        Assert.Equal(3 + count * 2, frame.Body.Length);
        for (var offset = 3; offset < frame.Body.Length; offset += 2)
        {
            if (BinaryPrimitives.ReadUInt16LittleEndian(frame.Body[offset..]) == RoundTableQuestIds.Introduction)
                return true;
        }
        return false;
    }

    private static bool IsMerlinPlacement(WireFrame frame) => frame.Is(0, 0x027F)
        && Encoding.ASCII.GetString(frame.Body[5..]) == MerlinPlacement;

    private static int[] ReadMerlinOperations(IEnumerable<WireFrame> frames) =>
        frames.Where(IsMerlinPlacement).Select(frame =>
        {
            Assert.Equal(frame.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]));
            return (int)frame.Body[0];
        }).ToArray();
}
