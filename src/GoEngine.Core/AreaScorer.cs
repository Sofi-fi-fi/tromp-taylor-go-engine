namespace GoEngine.Core;

// Area score of the current coloring: every stone counts for its color as it stands (no dead-stone removal),
// and an empty region counts for a color when it borders only that color; bordering both or neither, it is
// neutral. One pass over the points: each empty point not yet visited starts a flood fill of its whole region,
// which records the colors it borders, so the whole region is judged at once and each empty point is visited
// once. Judging every empty point by its own reach, as the Reference does, would cost a fill per point.
internal sealed class AreaScorer
{
    private readonly BoardView _board;

    // Scratch reused by every call, so scoring allocates nothing. Not game state: it is not journaled, and
    // Score leaves the board, hash and history untouched.
    private readonly bool[] _visited;
    private readonly int[] _stack;

    public AreaScorer(BoardView board)
    {
        _board = board;
        _visited = new bool[board.PointCount];
        _stack = new int[board.PointCount];
    }

    // Empty points visited by the latest Score, for tests: the work must equal the empty points, counted
    // rather than timed.
    public int Visits { get; private set; }

    public ScoreResult Score(decimal komi)
    {
        Array.Clear(_visited);
        Visits = 0;
        int black = 0;
        int white = 0;
        int neutral = 0;

        for (int i = 0; i < _board.PointCount; i++)
        {
            PointState state = _board[i];
            if (state == PointState.Black)
            {
                black++;
            }
            else if (state == PointState.White)
            {
                white++;
            }
            else if (!_visited[i])
            {
                (int size, bool bordersBlack, bool bordersWhite) = FillRegion(i);
                if (bordersBlack && !bordersWhite)
                {
                    black += size;
                }
                else if (bordersWhite && !bordersBlack)
                {
                    white += size;
                }
                else
                {
                    neutral += size;
                }
            }
        }

        return new ScoreResult(black, white, neutral, komi);
    }

    // An explicit stack instead of recursion: a 19x19 region can be 361 points deep.
    private (int Size, bool BordersBlack, bool BordersWhite) FillRegion(int start)
    {
        int size = 0;
        bool bordersBlack = false;
        bool bordersWhite = false;
        int top = 0;
        _visited[start] = true;
        _stack[top++] = start;

        while (top > 0)
        {
            int point = _stack[--top];
            size++;
            Visits++;
            foreach (int n in _board.Neighbours(point))
            {
                PointState state = _board[n];
                if (state == PointState.Empty)
                {
                    if (!_visited[n])
                    {
                        _visited[n] = true;
                        _stack[top++] = n;
                    }
                }
                else if (state == PointState.Black)
                {
                    bordersBlack = true;
                }
                else
                {
                    bordersWhite = true;
                }
            }
        }

        return (size, bordersBlack, bordersWhite);
    }
}
