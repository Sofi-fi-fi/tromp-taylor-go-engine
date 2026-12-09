using GoEngine.Core;

namespace GoEngine.Sgf;

/// <summary>One move of a game record: a stone of <paramref name="Color"/> or a pass.</summary>
/// <param name="Color">The player who moves; SGF gives it explicitly, so it may repeat.</param>
/// <param name="Point">The point played, or <see langword="null"/> for a pass.</param>
public readonly record struct GameMove(Color Color, Point? Point);
