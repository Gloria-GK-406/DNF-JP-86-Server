using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal static class BingoBoard
{
    private static readonly int[] Lines =
    [
        0b000000111, 0b000111000, 0b111000000,
        0b001001001, 0b010010010, 0b100100100,
        0b100010001, 0b001010100,
    ];

    public static BingoProgress Create(int day)
    {
        var board = new byte[9];
        for (var band = 0; band < 5; band++)
            board[band] = (byte)(1 + band * 10 + Random.Shared.Next(10));
        var remaining = Enumerable.Range(1, 50).Select(value => (byte)value)
            .Except(board).ToArray();
        Random.Shared.Shuffle(remaining);
        remaining.AsSpan(0, 4).CopyTo(board.AsSpan(5));
        Random.Shared.Shuffle(board);
        return new(board, 0, 0, day, 0, 0);
    }

    public static int CountLines(int marks) => Lines.Count(line => (marks & line) == line);

    public static int DrawIndex(BingoProgress progress, int band)
    {
        var low = (band - 1) * 10 + 1;
        Span<int> available = stackalloc int[9];
        var count = 0;
        for (var index = 0; index < progress.Board.Length; index++)
        {
            var value = progress.Board[index];
            if ((progress.Marks & (1 << index)) == 0 && value >= low && value < low + 10)
                available[count++] = index;
        }
        return count == 0 ? -1 : available[Random.Shared.Next(count)];
    }
}
