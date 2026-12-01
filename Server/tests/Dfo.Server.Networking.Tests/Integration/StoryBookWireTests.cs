using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Networking.Tests.Characterization.CharacterizationSteps;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class StoryBookWireTests
{
    [PvfFact]
    public async Task Reading_a_book_accepts_its_chapter_once_and_reuses_the_account_progress_at_entry()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var host = await CharacterizationHost.StartAsync(null, ct);
        const string login = "storybook-player";
        var ticket = await host.RegisterAndIssueTicketAsync(login, ct);

        async Task<WireClient> EnterAsync((string MId, string Ticket) entry, ushort rosterIndex, bool create)
        {
            var client = await host.ConnectAsync("story book", ct);
            await client.LoginAsync(entry.MId, entry.Ticket, ct);
            if (create)
            {
                await client.CreateCharacterAsync("StoryOne", ct);
                await client.CreateCharacterAsync("StoryTwo", ct);
            }
            await client.SelectCharacterAsync(ct, rosterIndex);
            return client;
        }

        using var unconfirmed = await EnterAsync(ticket, 0, create: true);
        Assert.Contains(unconfirmed.Frames, frame => frame.Is(0, 0x02BF) && frame.Body.SequenceEqual(U32(0)));
        await unconfirmed.MoveToSharedAreaAsync(ct);
        var grant = await TestGameplay.RunAsync(host.Services, () => TestUseCase.RunAsync(host.Services, () =>
            host.Services.GetRequiredService<IItemGrantDomainService>().GrantAllPersistentAsync(
                new(unconfirmed.WireUserId), 10149044, 2, ct)));
        var slots = grant.Items.Select(x => checked((ushort)A21InventoryLayout.ToGameSlot(x.Slot).Index)).ToArray();
        Assert.Equal(2, slots.Length);

        static byte[] ReadBookRequest(ushort slot, uint chapter) =>
            [.. U16(slot), 0, .. U32(0), .. U32(0x87), .. U32(chapter), .. U32(0)];

        async Task<ushort> ReadBookAsync(WireClient client, ushort slot, uint chapter, bool accepted)
        {
            var before = client.Frames.Count();
            await client.SendAsync(0x0204, ReadBookRequest(slot, chapter), ct);
            var sequence = client.LastOutboundSequence;
            await client.FenceAsync(ct);
            Assert.Contains(client.Frames.Skip(before), frame => frame.Is(1, 0x0204) &&
                frame.Body[0] == (accepted ? 1 : 0));
            return sequence;
        }

        async Task AcceptChapterAsync(WireClient client, bool accepted)
        {
            var before = client.Frames.Count();
            await client.SendAsync(0x001F, [.. U16(0x001F), .. U16(3104)], ct);
            await client.FenceAsync(ct);
            Assert.Contains(client.Frames.Skip(before), frame => frame.Is(1, 0x001F) &&
                frame.Body[0] == (accepted ? 1 : 0));
        }

        await AcceptChapterAsync(unconfirmed, accepted: false);
        await ReadBookAsync(unconfirmed, slots[0], 3104, accepted: true);
        unconfirmed.Dispose();

        using var first = await EnterAsync(await host.IssueTicketAsync(login, ct), 0, create: false);
        Assert.Contains(first.Frames, frame => frame.Is(0, 0x02BF) && frame.Body.SequenceEqual(U32(0)));
        await first.MoveToSharedAreaAsync(ct);
        await AcceptChapterAsync(first, accepted: false);
        await ReadBookAsync(first, slots[0], 3105, accepted: false);
        var beforeUse = first.Frames.Count();
        var readSequence = await ReadBookAsync(first, slots[0], 3104, accepted: true);
        Assert.DoesNotContain(first.Frames.Skip(beforeUse), frame => frame.Is(0, 0x023F) || frame.Is(0, 0x02BF));
        var beforeAccept = first.Frames.Count();
        await AcceptChapterAsync(first, accepted: true);
        var acceptanceFrames = first.Frames.Skip(beforeAccept).ToArray();
        Assert.Contains(acceptanceFrames, frame => frame.Is(0, 0x02BF) &&
            frame.Body.Length == 52 && frame.Body[4] == 0 && frame.Body.Slice(8, 4).SequenceEqual(U32(3104)));
        Assert.Equal(new ushort[] { 0x001F, 0x000E, 0x02BF }, acceptanceFrames.Where(frame =>
            frame.Is(1, 0x001F) || frame.Is(0, 0x000E) || frame.Is(0, 0x02BF)).Select(frame => frame.Type));
        await AcceptChapterAsync(first, accepted: false);
        var beforeReplay = first.Frames.Count();
        await first.SendAsync(0x0204, ReadBookRequest(slots[0], 3104), ct, replaySequence: readSequence);
        await first.FenceAsync(ct);
        Assert.DoesNotContain(first.Frames.Skip(beforeReplay), frame => frame.Is(1, 0x0204));
        Assert.Contains(first.Frames.Skip(beforeReplay), frame => frame.Is(0, 0x02BF) &&
            frame.Body.Length == 52 && frame.Body[4] == 0 && frame.Body.Slice(8, 4).SequenceEqual(U32(3104)));
        await ReadBookAsync(first, slots[1], 3104, accepted: false);
        Assert.Contains(first.Frames, frame => frame.Is(0, 0x02BF) &&
            frame.Body.Length == 52 && frame.Body[4] == 0 && frame.Body.Slice(8, 4).SequenceEqual(U32(3104)));

        first.Dispose();
        using var second = await EnterAsync(await host.IssueTicketAsync(login, ct), 1, create: false);
        Assert.Contains(second.Frames, frame => frame.Is(0, 0x02BF) &&
            frame.Body.Length == 52 && frame.Body[4] == 0 && frame.Body.Slice(8, 4).SequenceEqual(U32(3104)));
        await second.MoveToSharedAreaAsync(ct);
        var duplicate = await TestGameplay.RunAsync(host.Services, () => TestUseCase.RunAsync(host.Services, () =>
            host.Services.GetRequiredService<IItemGrantDomainService>().GrantAllPersistentAsync(
                new(second.WireUserId), 10149044, 1, ct)));
        var otherSlot = checked((ushort)A21InventoryLayout.ToGameSlot(Assert.Single(duplicate.Items).Slot).Index);
        await AcceptChapterAsync(second, accepted: false);
        await ReadBookAsync(second, otherSlot, 3104, accepted: false);

        await using (var connection = new SqliteConnection($"Data Source={host.DatabasePath};Mode=ReadOnly;Pooling=False"))
        {
            await connection.OpenAsync(ct);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT coalesce(sum(s.count), 0)
                FROM item_slots s JOIN items i ON i.item_uid = s.core_uid
                WHERE s.owner_scope = 'character' AND s.owner_id = $owner AND substr(i.item_core, 2, 4) = $item
                """;
            command.Parameters.AddWithValue("$item", U32(10149044));
            var owner = command.Parameters.Add("$owner", SqliteType.Integer);
            foreach (var character in new[] { first.WireUserId, second.WireUserId })
            {
                owner.Value = (long)character;
                Assert.Equal(1L, await command.ExecuteScalarAsync(ct));
            }
        }

        second.Dispose();

        using var resumed = await EnterAsync(await host.IssueTicketAsync(login, ct), 0, create: false);
        var beforeFinish = resumed.Frames.Count();
        await resumed.SendAsync(0x0022, [.. U16(0x0022), .. U16(3104), .. U16(0xFFFF), 1, 0, 0xFF, 0xFF], ct);
        await resumed.FenceAsync(ct);
        Assert.Contains(resumed.Frames.Skip(beforeFinish), frame => frame.Is(1, 0x0022) && frame.Body[0] == 0);
        await resumed.SendAsync(0x0021, [.. U16(0x0021), .. U16(3104), 0, 0], ct);
        await resumed.FenceAsync(ct);
        Assert.Contains(resumed.Frames.Skip(beforeFinish), frame => frame.Is(1, 0x0021) &&
            frame.Body.SequenceEqual(new byte[] { 1, 0x20, 0x0C, 0, 0, 0, 0 }));
        await resumed.SendAsync(0x0022, [.. U16(0x0022), .. U16(3104), .. U16(0xFFFF), 1, 0, 0xFF, 0xFF], ct);
        await resumed.FenceAsync(ct);
        Assert.Contains(resumed.Frames.Skip(beforeFinish), frame => frame.Is(1, 0x0022) && frame.Body[0] == 1);
        Assert.Contains(resumed.Frames.Skip(beforeFinish), frame => frame.Is(0, 0x02BF) &&
            frame.Body.Length == 52 && frame.Body[4] == 1 && frame.Body.Slice(8, 4).SequenceEqual(U32(3104)));

        resumed.Dispose();
        using var afterCompletion = await EnterAsync(await host.IssueTicketAsync(login, ct), 1, create: false);
        Assert.Contains(afterCompletion.Frames, frame => frame.Is(0, 0x02BF) &&
            frame.Body.Length == 52 && frame.Body[4] == 1 && frame.Body.Slice(8, 4).SequenceEqual(U32(3104)));
        using var unrelated = await host.EnterWorldAsync("unrelated", "storybook-other", "StoryThree", ct);
        Assert.Contains(unrelated.Frames, frame => frame.Is(0, 0x02BF) && frame.Body.SequenceEqual(U32(0)));
    }
}
