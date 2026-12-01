using System.Buffers.Binary;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.StoryBook;

internal sealed record StoryBookInfoMessage(IReadOnlyList<StoryBookChapter> Chapters)
    : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x02BF;

    internal override byte[] EncodeBody()
    {
        var body = new byte[checked(4 + Chapters.Count * 48)];
        BinaryPrimitives.WriteInt32LittleEndian(body, Chapters.Count);
        for (var index = 0; index < Chapters.Count; index++)
        {
            var entry = Chapters[index];
            var record = body.AsSpan(4 + index * 48, 48);
            record[0] = entry.Completed ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteInt32LittleEndian(record[4..], entry.QuestId);
            record[8] = entry.Job;
            var name = entry.CharacterName.AsSpan();
            // Keep a terminating zero and avoid truncating inside a roster name's UTF-8 code point.
            var length = Math.Min(name.Length, 31);
            while (length > 0 && length < name.Length && (name[length] & 0xC0) == 0x80)
                length--;
            name[..length].CopyTo(record[16..]);
        }
        return body;
    }
}
