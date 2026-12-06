using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

internal static class EventInformationPayloadCodec
{
    // ClientCompatibility patches A21 SetCodePage to 65001; the running client consumes UTF-8.
    private static readonly Encoding CalendarEncoding = new UTF8Encoding(false, true);

    public static byte[] Encode(IReadOnlyList<EventInfo> events)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, CalendarEncoding, leaveOpen: true);
        writer.Write(checked((ushort)events.Count));
        foreach (var entry in events)
        {
            writer.Write(checked((ushort)entry.EventId));
            writer.Write(0u);
            WriteText(entry.StartNotice);
            WriteText(entry.EndNotice);
            writer.Write((byte)(entry.HasDetail ? 1 : 0));
            // A21 HasDetail=0 still inserts the identity, then advances directly to the next record.
            if (!entry.HasDetail) continue;

            // A21 reader VA014196B0; flags 0/5 are the upstream seed, with semantics still unclosed.
            writer.Write((byte)0);
            writer.Write((byte)5);
            WriteText(entry.Title);
            WriteText(entry.ShortName);
            WriteText("");
            writer.Write(checked((uint)entry.StartsAt.ToUnixTimeSeconds()));
            writer.Write(checked((uint)entry.EndsAt.ToUnixTimeSeconds()));
            WriteText(entry.LinkKey);
            WriteText(entry.Description);
            writer.Write((byte)1);
        }
        // The A21 tail carries twelve numeric settings per declared event.
        var settings = events.Where(entry => entry.ClientSettings.Count != 0 || entry.Beanstalk is not null).ToArray();
        writer.Write(checked((byte)settings.Length));
        foreach (var entry in settings)
        {
            writer.Write(checked((ushort)entry.EventId));
            if (entry.Beanstalk is { } beanstalk)
            {
                WriteBeanstalkParameters(writer, beanstalk);
                continue;
            }
            if (entry.ClientSettings.Count > 12)
                throw new InvalidDataException("A21 event settings support at most twelve values.");
            foreach (var value in entry.ClientSettings) writer.Write(value);
            for (var i = entry.ClientSettings.Count; i < 12; i++) writer.Write(0u);
        }
        return buffer.ToArray();

        void WriteText(string text)
        {
            var bytes = CalendarEncoding.GetBytes(text);
            writer.Write((uint)bytes.Length);
            writer.Write(bytes);
        }
    }
    private static void WriteBeanstalkParameters(BinaryWriter writer, BeanstalkCalendarFacts facts)
    {
        // A21 reads the potion in word 0 and the dungeon in word 2 of the twelve-word row.
        Span<byte> row = stackalloc byte[12 * sizeof(uint)];
        row.Clear();
        BinaryPrimitives.WriteUInt32LittleEndian(row, checked((uint)facts.PotionItemId));
        BinaryPrimitives.WriteUInt32LittleEndian(row[(2 * sizeof(uint))..], checked((uint)facts.DungeonId));
        writer.Write(row);
    }
}

internal sealed record EventInformationMessage(EventInfo[] Information) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x006C;
    internal override byte[] EncodeBody() => EventInformationPayloadCodec.Encode(Information);
}

internal sealed record ScheduledActivityStateMessage(ScheduledActivityState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x033F;
    internal override byte[] EncodeBody()
    {
        var body = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(body, checked((uint)State.Category));
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), State.Open ? 1u : 0u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), checked((uint)State.ContentId));
        return body;
    }
}

internal sealed record ScheduledDungeonStateMessage(ScheduledDungeonState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x033F;
    internal override byte[] EncodeBody()
    {
        // A21 VA01192C10: category, state, content ID, opaque value; four u32.
        var body = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), State.Open ? 1u : 0u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), checked((uint)State.DungeonId));
        return body;
    }
}

internal sealed record ScheduledQuestStateMessage(ScheduledQuestState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x033F;
    internal override byte[] EncodeBody()
    {
        // A21 VA011C2550 selects schedule category 1, consumed by VA00E4F660.
        var body = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(body, 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), State.Open ? 1u : 0u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), checked((uint)State.QuestId));
        return body;
    }
}

internal sealed record ServerEventBaselineMessage : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x006C;
    internal override byte[] EncodeBody() => new byte[3];
}
