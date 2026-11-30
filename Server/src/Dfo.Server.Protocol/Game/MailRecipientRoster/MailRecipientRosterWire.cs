using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.MailRecipientRoster;

internal sealed class MailRecipientRosterDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (!body.IsEmpty)
            throw new InvalidDataException("Expected an empty mail recipient roster request.");

        return new MailRecipientRosterRequest(metadata);
    }
}

internal sealed class MailRecipientRosterNoticeEncoder : GameNotiMessageEncoder<MailRecipientRosterNotice>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(MailRecipientRosterNotice message)
    {
        // The A21 reader uses a 30-byte C-string buffer, including the terminator.
        var names = message.Names
            .Where(name => name.Length is > 0 and < 30 && !name.AsSpan().Contains((byte)0))
            .Take(byte.MaxValue)
            .ToArray();

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(message.ServerGroup);
        writer.Write((byte)names.Length);
        foreach (var name in names)
        {
            // A21 reads this u32 into a local and discards it (RVA 0x00D89C24).
            writer.Write(0u);
            writer.Write(name.Length);
            writer.Write(name);
        }
        return OnePayload(message, stream.ToArray());
    }
}
