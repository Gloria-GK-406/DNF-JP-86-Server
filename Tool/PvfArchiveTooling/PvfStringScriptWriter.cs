using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Dfo.Pvf.Codec;
using Dfo.Pvf.Container;

// Preserve file identities, string offsets and existing body chunks while replacing one script.
internal static class PvfStringScriptWriter
{
    internal static (byte[] Bytes, int StringOffset, byte[] Script) Append(
        byte[] source, int entry, string strings, Func<int, byte[]> buildScript, bool wide = true)
    {
        var headerBytes = source.AsSpan(0, PvfHeader.Size).ToArray();
        PvfCipher.DecryptSection("HeaD", headerBytes);
        var header = PvfHeader.Read(headerBytes, source.Length);
        var layout = new SectionLayout(header);
        var names = source.AsSpan((int)layout.NameTableOffset, header.NameTableSize);
        const uint narrowMask = 0xAA74472Eu;
        var poolHeader = wide ? checked(16 + (int)(BinaryPrimitives.ReadUInt32LittleEndian(names[8..]) ^ narrowMask)) : 8;
        var mask = wide ? 0x9A82F037u : narrowMask;
        var key = wide ? "sTrW" : "sTrA";
        var compressedLength = checked((int)(BinaryPrimitives.ReadUInt32LittleEndian(names[poolHeader..]) ^ mask));
        var rawLength = BinaryPrimitives.ReadInt32LittleEndian(names[(poolHeader + 4)..]) ^ compressedLength;
        var compressedPool = names.Slice(poolHeader + 8, compressedLength).ToArray();
        PvfCipher.DecryptStringTable(key, compressedPool);
        using var pool = new MemoryStream();
        using (var zlib = new ZLibStream(new MemoryStream(compressedPool), CompressionMode.Decompress))
            zlib.CopyTo(pool);
        if (pool.Length != rawLength || rawLength < 1 || pool.GetBuffer()[rawLength - 1] != 0
            || wide && (rawLength < 2 || (rawLength & 1) != 0 || pool.GetBuffer()[rawLength - 2] != 0))
            throw new InvalidDataException("Invalid string table.");
        // The low bit selects the pool. Wide offsets index UTF-16 code units; narrow offsets index bytes.
        var stringOffset = wide ? checked((int)pool.Length) | 1 : checked((int)pool.Length * 2);
        pool.Write((wide ? Encoding.Unicode : Encoding.UTF8).GetBytes(strings + "\0"));
        var newPool = Compress(pool.ToArray());
        PvfCipher.DecryptStringTable(key, newPool);
        var updatedNames = new byte[checked(names.Length - compressedLength + newPool.Length)];
        names[..poolHeader].CopyTo(updatedNames);
        var newPoolHeader = updatedNames.AsSpan(poolHeader, 8);
        BinaryPrimitives.WriteUInt32LittleEndian(newPoolHeader, (uint)newPool.Length ^ mask);
        BinaryPrimitives.WriteInt32LittleEndian(newPoolHeader[4..], checked((int)pool.Length) ^ newPool.Length);
        newPool.CopyTo(updatedNames.AsSpan(poolHeader + 8));
        names[(poolHeader + 8 + compressedLength)..].CopyTo(updatedNames.AsSpan(poolHeader + 8 + newPool.Length));

        var script = buildScript(stringOffset);
        return (ReplaceScript(source, entry, script, updatedNames), stringOffset, script);
    }

    internal static byte[] ReplaceScript(byte[] source, int entry, byte[] script, ReadOnlySpan<byte> replacementNames = default)
    {
        var headerBytes = source.AsSpan(0, PvfHeader.Size).ToArray();
        PvfCipher.DecryptSection("HeaD", headerBytes);
        var header = PvfHeader.Read(headerBytes, source.Length);
        var layout = new SectionLayout(header);
        if (replacementNames.IsEmpty)
            replacementNames = source.AsSpan((int)layout.NameTableOffset, header.NameTableSize);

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
        BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(44), replacementNames.Length);
        PvfCipher.DecryptSection("HeaD", headerBytes);

        using var output = new MemoryStream();
        output.Write(headerBytes);
        output.Write(entries);
        output.Write(source.AsSpan((int)layout.HashTableOffset, header.HashTableSize));
        output.Write(replacementNames);
        output.Write(chunks);
        output.Write(source.AsSpan((int)layout.BodyOffset, header.BodySize));
        output.Write(chunk);
        output.Write(source.AsSpan((int)layout.BodyOffset + header.BodySize));
        return output.ToArray();
    }

    private static byte[] Compress(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(bytes);
        return output.ToArray();
    }
}
