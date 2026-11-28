using System.Buffers.Binary;
using Dfo.Server.Testing;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class GoldLimitUpgradeWireTests
{
    [PvfFact]
    public async Task UpgradeProjectsGoldAndTierThenReturnsThePersistedTierOnReconnect()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(null, ct);
        using (var client = await server.EnterWorldAsync("original", "gold-limits", "Gold", ct,
            () => server.ExecuteSqlAsync("""
                UPDATE characters SET exp=449999999 WHERE character_id=1;
                UPDATE character_stats SET carried_gold=10000000 WHERE character_id=1;
                """, ct)))
        {
            Assert.Equal(new byte[] { 0 }, Assert.Single(client.Frames, f => f.Is(0, 0x039B)).Body.ToArray());
            var start = client.Frames.Count();
            var request = new byte[15];
            request[14] = 1;
            await client.SendAsync(0x03BA, request, ct);
            await client.FenceAsync(ct);

            var frames = client.Frames.Skip(start).ToArray();
            Assert.Equal(new byte[] { 1, 1, 0, 0, 0, 0 }, Assert.Single(frames, f => f.Is(1, 0x03BA)).Body.ToArray());
            Assert.Equal(new byte[] { 1 }, Assert.Single(frames, f => f.Is(0, 0x039B)).Body.ToArray());
            var gold = Assert.Single(frames, f => f.Is(0, 0x000E));
            Assert.Equal(5_000_000, BinaryPrimitives.ReadInt32LittleEndian(gold.Body[9..]));

            start = client.Frames.Count();
            await client.SendAsync(0x03BA, request, ct);
            await client.FenceAsync(ct);
            var refused = client.Frames.Skip(start).Where(f => !f.Is(1, WireClient.FenceType));
            var refusal = Assert.Single(refused);
            Assert.True(refusal.Is(1, 0x03BA));
            Assert.Equal(new byte[] { 0, 0, 0, 2, 0, 0, 0 }, refusal.Body.ToArray());
        }

        var (mId, ticket) = await server.IssueTicketAsync("gold-limits", ct);
        using var reconnect = await server.ConnectAsync("reconnect", ct);
        await reconnect.LoginAsync(mId, ticket, ct);
        await reconnect.CreateCharacterAsync("Another", ct);
        await reconnect.SelectCharacterAsync(ct);
        Assert.Equal(new byte[] { 0 }, Assert.Single(reconnect.Frames, f => f.Is(0, 0x0331)).Body.ToArray());
        Assert.Equal(new byte[] { 1 }, Assert.Single(reconnect.Frames, f => f.Is(0, 0x039B)).Body.ToArray());
        var main = Assert.Single(reconnect.Frames, f => f.Is(0, 0x000D) && f.Body[0] == 0);
        Assert.Equal(5_000_000, BinaryPrimitives.ReadInt32LittleEndian(main.Body[11..]));
        await reconnect.SendAsync(0x0007, [], ct);
        await reconnect.FenceAsync(ct);
        await reconnect.SelectCharacterAsync(ct, rosterIndex: 1);
        Assert.Equal(new byte[] { 0 }, reconnect.Frames.Last(f => f.Is(0, 0x039B)).Body.ToArray());
    }
}
