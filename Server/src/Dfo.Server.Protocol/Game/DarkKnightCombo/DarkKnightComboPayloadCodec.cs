using System.Buffers.Binary;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Protocol.Game.DarkKnightCombo;

internal static class DarkKnightComboPayloadCodec
{
    internal static bool TryReadBlock(ReadOnlySpan<byte> body, bool allowSkippedRecords,
        out byte pageIndex, out IReadOnlyList<DarkKnightComboSequence> sequences)
    {
        pageIndex = 0;
        sequences = [];
        if (body.Length < 2 || body[0] > 1)
            return false;

        var declared = body[1];
        var actual = new List<DarkKnightComboSequence>(declared);
        var roots = new HashSet<ushort>();
        var remainder = body[2..];
        // The client writes the vector length before filtering null/non-combo records.
        while (!remainder.IsEmpty && actual.Count < declared)
        {
            if (remainder.Length < 3)
                return false;

            var root = BinaryPrimitives.ReadUInt16LittleEndian(remainder);
            var count = remainder[2];
            var size = 3 + count * sizeof(ushort);
            if (root is 0 or > (ushort)short.MaxValue || !roots.Add(root) || remainder.Length < size)
                return false;

            var children = new ushort[count];
            for (var index = 0; index < count; index++)
                children[index] = BinaryPrimitives.ReadUInt16LittleEndian(remainder[(3 + index * sizeof(ushort))..]);

            actual.Add(new(root, children));
            remainder = remainder[size..];
        }

        if (!remainder.IsEmpty || (!allowSkippedRecords && actual.Count != declared))
            return false;

        pageIndex = body[0];
        sequences = actual;
        return true;
    }

    internal static byte[] EncodeBlock(byte pageIndex, IReadOnlyList<DarkKnightComboSequence> sequences)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(pageIndex);
        writer.Write(checked((byte)sequences.Count));
        foreach (var sequence in sequences)
        {
            writer.Write(sequence.RootSkillId);
            writer.Write(checked((byte)sequence.ChildSkillIds.Count));
            foreach (var child in sequence.ChildSkillIds)
                writer.Write(child);
        }
        return stream.ToArray();
    }

    internal static bool TryReadStoredBlock(DarkKnightComboEntryState state,
        out IReadOnlyList<DarkKnightComboSequence> sequences) =>
        TryReadBlock(state.EncodedBody, allowSkippedRecords: false, out var pageIndex, out sequences)
        && pageIndex == state.PageIndex;

    internal static byte[] EncodeNotification(IReadOnlyList<DarkKnightComboEntryState> combos)
    {
        var pages = combos.Where(page => TryReadStoredBlock(page, out _)).OrderBy(page => page.PageIndex).ToArray();
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)0); // Entry loads the saved vectors without reopening or refreshing the skill window.
        writer.Write(checked((byte)pages.Length));
        foreach (var page in pages)
            writer.Write(page.EncodedBody);
        return stream.ToArray();
    }
}
