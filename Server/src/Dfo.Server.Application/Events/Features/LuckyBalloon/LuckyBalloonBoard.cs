using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyBalloonBoard
{
    private const int Width = 8;
    private const int CellCount = Width * Width;
    private readonly byte[] colors;
    private readonly int special;
    private readonly int effect;

    internal LuckyBalloonBoard(AccountId account, string season, long week, int resets)
    {
        var key = FormattableString.Invariant($"{account.Value}:{season}:{week}:{resets}");
        var seed = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        colors = Enumerable.Range(0, CellCount).Select(i => (byte)(i / 16)).ToArray();
        Span<byte> draw = stackalloc byte[32];
        for (var i = colors.Length - 1; i > 0; i--)
        {
            // The week and reset count identify this layout even after a server restart.
            SHA256.HashData(seed, draw);
            draw.CopyTo(seed);
            var swap = (int)(BinaryPrimitives.ReadUInt32LittleEndian(draw) % (i + 1));
            (colors[i], colors[swap]) = (colors[swap], colors[i]);
        }
        special = seed[^1] % CellCount;
        effect = seed[^2] % 4;
    }

    internal ImmutableArray<LuckyBalloonCell> Cells(ulong popped) =>
        [.. colors.Select((color, index) => new LuckyBalloonCell(color, IsPopped(popped, index), index == special))];

    internal ulong Throw(ulong popped, int color, int seed)
    {
        var targets = Enumerable.Range(0, CellCount).Where(i => colors[i] == color && !IsPopped(popped, i)).ToArray();
        if (targets.Length == 0) return 0;
        var hit = targets[new Random(seed).Next(targets.Length)];
        var hits = hit == special ? SpecialHits(hit) : 1UL << hit;
        return hits & ~popped;
    }

    private ulong SpecialHits(int center)
    {
        var row = center / Width;
        var col = center % Width;
        if (effect == 1) return 0xffUL << (Width * row);
        if (effect == 2) return 0x0101010101010101UL << col;

        var hits = 1UL << center;
        for (var i = 0; i < colors.Length; i++)
        {
            var affected = effect == 0 ? Math.Abs(i / Width - row) <= 1 && Math.Abs(i % Width - col) <= 1
                : colors[i] == 2; // The third A21 dart is blue.
            if (affected) hits |= 1UL << i;
        }
        return hits;
    }

    internal int CompletedColors(ulong popped) => 4 - colors.Where((_, i) => !IsPopped(popped, i)).Distinct().Count();

    private static bool IsPopped(ulong popped, int index) => (popped & (1UL << index)) != 0;
}
