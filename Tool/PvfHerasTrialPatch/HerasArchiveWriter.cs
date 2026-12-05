using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Dfo.Pvf.Codec;
using Dfo.Pvf.Container;

// Same append-only archive approach as PvfCollectionBoxTextPatch: existing string offsets,
// file table identities and body chunks are copied through unchanged.
internal static class HerasArchiveWriter
{
    internal static (byte[] Bytes, int GridOffset, byte[] Script) AppendGridAndScript(
        byte[] source, int entry, string grid, Func<int, byte[]> buildScript)
    {
        var headerBytes = source.AsSpan(0, PvfHeader.Size).ToArray();
        PvfCipher.DecryptSection("HeaD", headerBytes);
        var header = PvfHeader.Read(headerBytes, source.Length);
        var layout = new SectionLayout(header);
        var names = source.AsSpan((int)layout.NameTableOffset, header.NameTableSize);
        var wideHeader = checked(16 + (int)(BinaryPrimitives.ReadUInt32LittleEndian(names[8..]) ^ 0xAA74472Eu));
        var wideLength = checked((int)(BinaryPrimitives.ReadUInt32LittleEndian(names[wideHeader..]) ^ 0x9A82F037u));
        var rawLength = BinaryPrimitives.ReadInt32LittleEndian(names[(wideHeader + 4)..]) ^ wideLength;
        var encryptedWide = names.Slice(wideHeader + 8, wideLength).ToArray();
        PvfCipher.DecryptStringTable("sTrW", encryptedWide);
        using var wide = new MemoryStream();
        using (var zlib = new ZLibStream(new MemoryStream(encryptedWide), CompressionMode.Decompress))
            zlib.CopyTo(wide);
        if (wide.Length != rawLength || rawLength < 2 || (rawLength & 1) != 0
            || wide.GetBuffer()[rawLength - 1] != 0 || wide.GetBuffer()[rawLength - 2] != 0)
            throw new InvalidDataException("Invalid wide string table.");
        wide.Write(Encoding.Unicode.GetBytes(grid + "\0"));
        var newWide = Compress(wide.ToArray());
        PvfCipher.DecryptStringTable("sTrW", newWide);
        var namesLength = checked(names.Length - wideLength + newWide.Length);

        var gridOffset = rawLength | 1;
        var script = buildScript(gridOffset);
        var chunk = Compress(script);
        PvfCipher.DecryptSection("BodY", chunk);
        var chunks = new byte[checked(layout.ChunkTableLength + PvfHeader.ChunkEntrySize)];
        source.AsSpan((int)layout.ChunkTableOffset, layout.ChunkTableLength).CopyTo(chunks);
        PvfCipher.DecryptSection("GRPI", chunks.AsSpan(0, layout.ChunkTableLength));
        if (BinaryPrimitives.ReadInt32LittleEndian(chunks.AsSpan(layout.ChunkTableLength - PvfHeader.ChunkEntrySize)) != header.BodySize)
            throw new InvalidDataException("Body has unindexed bytes.");
        var bodyLength = checked(header.BodySize + chunk.Length);
        BinaryPrimitives.WriteInt32LittleEndian(chunks.AsSpan(layout.ChunkTableLength), bodyLength);
        BinaryPrimitives.WriteInt32LittleEndian(chunks.AsSpan(layout.ChunkTableLength + 4), script.Length);
        PvfCipher.DecryptSection("GRPI", chunks);
        var entries = source.AsSpan((int)layout.FileTableOffset, layout.FileTableLength).ToArray();
        var row = entries.AsSpan(entry * PvfHeader.FileEntrySize, PvfHeader.FileEntrySize);
        BinaryPrimitives.WriteInt32LittleEndian(row[8..], header.ChunkCount);
        BinaryPrimitives.WriteInt32LittleEndian(row[12..], 0);
        BinaryPrimitives.WriteInt32LittleEndian(row[16..], script.Length);
        BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(32), bodyLength);
        BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(36), checked(header.ChunkCount + 1));
        BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(44), namesLength);
        PvfCipher.DecryptSection("HeaD", headerBytes);

        using var output = new MemoryStream();
        output.Write(headerBytes);
        output.Write(entries);
        output.Write(source.AsSpan((int)layout.HashTableOffset, header.HashTableSize));
        output.Write(names[..wideHeader]);
        Span<byte> newWideHeader = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(newWideHeader, (uint)newWide.Length ^ 0x9A82F037u);
        BinaryPrimitives.WriteInt32LittleEndian(newWideHeader[4..], checked((int)wide.Length) ^ newWide.Length);
        output.Write(newWideHeader);
        output.Write(newWide);
        output.Write(names[(wideHeader + 8 + wideLength)..]);
        output.Write(chunks);
        output.Write(source.AsSpan((int)layout.BodyOffset, header.BodySize));
        output.Write(chunk);
        output.Write(source.AsSpan((int)layout.BodyOffset + header.BodySize));
        return (output.ToArray(), gridOffset, script);
    }

    private static byte[] Compress(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(bytes);
        return output.ToArray();
    }
}
