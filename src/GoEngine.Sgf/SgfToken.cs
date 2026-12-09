namespace GoEngine.Sgf;

// Text: the identifier, the unescaped value without brackets, or the punctuation character itself.
internal readonly record struct SgfToken(SgfTokenKind Kind, string Text, SgfPosition Position);
