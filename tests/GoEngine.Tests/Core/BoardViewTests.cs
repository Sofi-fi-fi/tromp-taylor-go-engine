using System.Runtime.CompilerServices;
using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Core;

public class BoardViewTests
{
    // Catches: a tracker that hands out its mutable Board, whose indexer setter bypasses the bookkeeping.
    [Fact]
    public void TrackerBoard_IsAReadOnlyStructWithoutSetter()
    {
        Type type = typeof(ChainTracker).GetProperty(nameof(ChainTracker.Board))!.PropertyType;

        Assert.Equal(typeof(BoardView), type);
        Assert.True(type.IsValueType);
        Assert.True(type.IsDefined(typeof(IsReadOnlyAttribute), false));
        Assert.All(type.GetProperties(), p => Assert.False(p.CanWrite, $"{p.Name} has a setter."));
    }

    [Fact]
    public void View_ForwardsEveryReadToItsBoard()
    {
        Board board = new(5);
        board[7] = PointState.Black;
        BoardView view = new(board);

        Assert.Equal(5, view.Size);
        Assert.Equal(25, view.PointCount);
        Assert.Equal(PointState.Black, view[7]);
        Assert.Equal(PointState.Empty, view[8]);
        Assert.Equal(13, view.IndexOf(new Point(3, 2)));
        Assert.Equal(new Point(3, 2), view.PointAt(13));
        Assert.True(view.Contains(new Point(4, 4)));
        Assert.False(view.Contains(new Point(5, 4)));
        Assert.Equal(board.Neighbours(12).ToArray(), view.Neighbours(12).ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => view.IndexOf(new Point(-1, 0)));
    }

    [Fact]
    public void View_SeesLaterWritesToItsBoard()
    {
        Board board = new(3);
        BoardView view = new(board);

        board[4] = PointState.White;

        Assert.Equal(PointState.White, view[4]);
    }
}
