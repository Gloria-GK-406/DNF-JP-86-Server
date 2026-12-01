using Dfo.Server.Testing;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class CeraShopRecipientWireTests
{
    [PvfFact]
    public async Task The_native_gift_query_replies_on_the_same_connection_with_only_the_query_result()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(null, ct);
        using (var recipient = await server.EnterWorldAsync("recipient", "gift-b", "Shop456B", ct)) { }
        using var sender = await server.EnterWorldAsync("buyer", "gift-a", "Shop456A", ct);

        var capturedQuery = Convert.FromHexString("0800000053686F7034353642");
        byte[] targetReply = [1, .. capturedQuery, 1, 0, 0, 0, 1, 0, 0, 0];
        await ExpectAsync(capturedQuery, targetReply);
        await ExpectAsync(WireClient.DStrings("Shop456A"), [0, 7]);
        await ExpectAsync(WireClient.DStrings("NoSuchName"), [0, 0x15]);
        await ExpectAsync([.. capturedQuery, 0], [0, 2]);
        await ExpectAsync(capturedQuery[..^1], [0, 2]);
        await ExpectAsync(capturedQuery, targetReply);
        await server.ExecuteSqlAsync("UPDATE characters SET delete_flag=1 WHERE name='Shop456B'", ct);
        await ExpectAsync(capturedQuery, [0, 0x15]);

        await sender.SendAsync(0x0007, [], ct);
        await sender.FenceAsync(ct);
        await ExpectAsync(capturedQuery, [0, 2]);

        async Task ExpectAsync(byte[] request, byte[] expected)
        {
            var start = sender.Frames.Count();
            await sender.SendAsync(0x0088, request, ct);
            await sender.FenceAsync(ct);
            var reply = Assert.Single(sender.Frames.Skip(start), frame => !frame.Is(1, WireClient.FenceType));
            Assert.True(reply.Is(1, 0x0088));
            Assert.Equal(expected, reply.Body.ToArray());
        }
    }
}
