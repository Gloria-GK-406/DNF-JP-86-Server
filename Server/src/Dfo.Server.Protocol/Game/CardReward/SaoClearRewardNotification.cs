using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.CardReward;

internal sealed record SaoClearRewardNotification(
    ushort LowerGoldPrice, IReadOnlyList<ClearSettlementMemberCards> Members) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameSaoClearReward;
}

internal sealed class SaoClearRewardEncoder : GameNotiMessageEncoder<SaoClearRewardNotification>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SaoClearRewardNotification message) =>
        OnePayload(message, Body(message));

    internal static byte[] Body(SaoClearRewardNotification message)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        // A21 reads the first pair of scalars without using them on the available normal UI path.
        writer.Write(0u);
        writer.Write((ushort)0);
        WriteRow(writer, message.Members, ClearRewardCardKind.Free);
        writer.Write(0u); // PVF's zero fee template selects gold.
        writer.Write(message.LowerGoldPrice);
        WriteRow(writer, message.Members, ClearRewardCardKind.Paid);
        return stream.ToArray();
    }

    private static void WriteRow(BinaryWriter writer, IReadOnlyList<ClearSettlementMemberCards> members,
        ClearRewardCardKind kind)
    {
        for (var seat = 0; seat < CardRewardPayloadCodec.WirePositionCount; seat++)
        {
            var member = members.SingleOrDefault(member => member.Seat == seat);
            var item = member?.Cards.Cards.SlotAt(kind, 0)?.Item;
            if (item is not { } prize)
            {
                writer.Write((byte)0);
                continue;
            }

            writer.Write((byte)2);
            // The shared panel takes displayed items from entry 1. Entry 0 is the gold placeholder.
            writer.Write(0u);
            writer.Write(0u);
            writer.Write(checked((uint)prize.ItemId));
            writer.Write(checked((uint)prize.Quantity));
        }
    }
}
