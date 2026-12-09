namespace GoEngine.Sgf;

// Offset is 0-based in UTF-16 code units; Line and Column are 1-based, as editors show them.
internal readonly record struct SgfPosition(int Offset, int Line, int Column);
