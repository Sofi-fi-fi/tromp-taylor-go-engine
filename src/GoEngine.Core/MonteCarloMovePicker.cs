namespace GoEngine.Core;

/// <summary>
/// Chooses a move by flat Monte Carlo: every legal candidate is scored by the share of random games
/// from the position after it that its player wins.
/// </summary>
/// <remarks>
/// Flat, not a search tree (MCTS/UCT): one level of evaluation is enough here, leaves no tree to keep
/// consistent with undo, and gives the same answer for the same seed. UCT is the known next step.
/// </remarks>
public sealed class MonteCarloMovePicker
{
    // Random play that never fills its own eyes ends by itself in about size * size moves; the cap only stops
    // long ko-like capture cycles, which positional superko already makes finite but not short.
    internal const int MaxPlayoutMovesFactor = 3;

    private readonly IGoEngineFactory _factory;
    private readonly int _playouts;

    /// <summary>Creates a picker.</summary>
    /// <param name="factory">Loads the games that playouts run on.</param>
    /// <param name="playouts">
    /// Random games per choice, not negative; <c>0</c> chooses the first legal candidate in random order.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="factory"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="playouts"/> is negative.</exception>
    public MonteCarloMovePicker(IGoEngineFactory factory, int playouts)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentOutOfRangeException.ThrowIfNegative(playouts);

        _factory = factory;
        _playouts = playouts;
    }

    /// <summary>
    /// Chooses a legal move for <paramref name="color"/> on an empty point that is not its own eye, without
    /// playing it; <paramref name="game"/> is left exactly as it was, undo history included.
    /// </summary>
    /// <param name="game">The game to move in.</param>
    /// <param name="rules">The rules of <paramref name="game"/>, used for playouts; the same board size.</param>
    /// <param name="color">A defined <see cref="Color"/>: the player to choose for.</param>
    /// <param name="komi">
    /// Komi for judging playouts; separate from <see cref="RuleSet.Komi"/>, because a GTP controller sets its own.
    /// </param>
    /// <param name="random">The only source of randomness, so a fixed seed gives a fixed answer.</param>
    /// <returns>The move, or <see langword="null"/> to pass when no candidate is legal.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="game"/>, <paramref name="rules"/> or <paramref name="random"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="color"/> is undefined.</exception>
    /// <exception cref="ArgumentException"><paramref name="rules"/> has another board size.</exception>
    public Point? Choose(IGoEngine game, RuleSet rules, Color color, decimal komi, Random random)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(random);
        if (!Enum.IsDefined(color))
        {
            throw new ArgumentOutOfRangeException(nameof(color), color, "Undefined color.");
        }

        PositionSnapshot position = game.Snapshot();
        if (rules.Size != position.Size)
        {
            throw new ArgumentException("The rules are for another board size.", nameof(rules));
        }

        // One shuffle of the candidates, as genmove did before Monte Carlo: with 0 playouts the answer is the
        // first legal candidate in this order and the random stream is consumed identically, so the result
        // still depends only on the rules and the sequence of calls.
        Point[] candidates = MoveCandidates.For(position, color);
        random.Shuffle(candidates);
        List<(Point Move, PositionSnapshot After)> legal = LegalMoves(game, candidates, color);
        if (legal.Count == 0)
        {
            return null;
        }

        // Round-robin in shuffled order, so every candidate gets the same number of playouts (give or take one).
        // With fewer playouts than candidates only the first ones are evaluated: the shuffle makes them a
        // uniform random sample, and the rest are never chosen.
        double[] wins = new double[legal.Count];
        int[] runs = new int[legal.Count];
        for (int i = 0; i < _playouts; i++)
        {
            int index = i % legal.Count;
            wins[index] += Playout(rules, legal[index].After, color, komi, random);
            runs[index]++;
        }

        // Evaluated candidates form a prefix, so the scan stops at the first unevaluated one. Strict comparison:
        // a tie keeps the earlier candidate in shuffled order, so with 0 playouts the first legal one wins.
        int best = 0;
        for (int index = 1; index < legal.Count && runs[index] > 0; index++)
        {
            if (wins[index] / runs[index] > wins[best] / runs[best])
            {
                best = index;
            }
        }

        return legal[best].Move;
    }

    // Win 1, loss 0, an exact draw (integer komi) 0.5: the margin is Black's area minus White's area and komi.
    internal static double Outcome(decimal blackArea, decimal whiteArea, decimal komi, Color color)
    {
        decimal margin = blackArea - whiteArea - komi;
        if (margin == 0)
        {
            return 0.5;
        }

        bool blackWins = margin > 0;
        return blackWins == (color == Color.Black) ? 1 : 0;
    }

    // Legality is tested on the real game, so superko sees its whole history; a rejected Play changes nothing
    // and an accepted one is undone at once, so the game ends exactly as it was.
    private static List<(Point Move, PositionSnapshot After)> LegalMoves(IGoEngine game, Point[] candidates, Color color)
    {
        var legal = new List<(Point Move, PositionSnapshot After)>();
        foreach (Point point in candidates)
        {
            if (game.Play(point, color).IsOk)
            {
                legal.Add((point, game.Snapshot()));
                game.Undo();
            }
        }

        return legal;
    }

    // A random game from the position after the candidate, the opponent moving first. Known approximation: a
    // loaded game's superko history holds only its starting position, so a playout may repeat an earlier
    // position of the real game. This only blurs the estimate; the chosen move itself was checked on the real game.
    private double Playout(RuleSet rules, PositionSnapshot start, Color color, decimal komi, Random random)
    {
        IGoEngine playout = _factory.Load(rules, start);
        Color mover = color.Opposite();
        int passes = 0;
        int maxMoves = MaxPlayoutMovesFactor * rules.Size * rules.Size;
        for (int moves = 0; passes < PositionSnapshot.PassesToEndGame && moves < maxMoves; moves++)
        {
            if (PlayRandomMove(playout, mover, random))
            {
                passes = 0;
            }
            else
            {
                playout.Pass(mover);
                passes++;
            }

            mover = mover.Opposite();
        }

        // Areas only: ScoreResult carries the rule set's komi, and the caller's komi may differ.
        ScoreResult score = playout.Score();
        return Outcome(score.BlackArea, score.WhiteArea, komi, color);
    }

    // The choice genmove made before Monte Carlo, without undo: shuffle the candidates, play the first accepted.
    private static bool PlayRandomMove(IGoEngine playout, Color mover, Random random)
    {
        Point[] candidates = MoveCandidates.For(playout.Snapshot(), mover);
        random.Shuffle(candidates);
        foreach (Point point in candidates)
        {
            if (playout.Play(point, mover).IsOk)
            {
                return true;
            }
        }

        return false;
    }
}
