namespace GoEngine.Sgf;

/// <summary>Reads SGF FF[4] text into game trees, without checking the game they describe.</summary>
public static class SgfParser
{
    /// <summary>Parses a whole SGF file.</summary>
    /// <exception cref="SgfParseException">The text is not valid FF[4]; the only exception for bad input.</exception>
    public static SgfCollection Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var reader = new Reader(SgfLexer.Tokenize(text, out SgfPosition end));
        if (reader.AtEnd)
        {
            throw new SgfParseException("The collection is empty: expected '('.", end);
        }

        var trees = new List<SgfGameTree>();
        while (!reader.AtEnd)
        {
            trees.Add(reader.ReadGameTree());
        }

        return new SgfCollection(trees);
    }

    // Grammar (FF[4], sgf.html): GameTree = "(" Sequence GameTree* ")"; Sequence = Node+;
    // Node = ";" Property*; Property = PropIdent PropValue+.
    // Nesting is kept on an explicit stack of open trees, not by recursion: a deeply nested file
    // must end in SgfParseException or a result, never in an uncatchable StackOverflowException.
    private sealed class Reader(IReadOnlyList<SgfToken> tokens)
    {
        private int index;

        public bool AtEnd => index >= tokens.Count;

        private SgfToken Current => tokens[index];

        public SgfGameTree ReadGameTree()
        {
            var open = new Stack<OpenTree>();
            Open(open);
            while (true)
            {
                if (AtEnd)
                {
                    // Reported at the innermost unclosed '(', as for an unclosed value: that is
                    // where the missing ')' belongs.
                    throw new SgfParseException("Game tree is not closed with ')'.", open.Peek().Start);
                }

                SgfToken token = Current;
                if (token.Kind == SgfTokenKind.OpenParen)
                {
                    Open(open);
                }
                else if (token.Kind == SgfTokenKind.CloseParen)
                {
                    index++;
                    OpenTree closed = open.Pop();
                    var tree = new SgfGameTree(closed.Sequence, closed.Variations);
                    if (open.Count == 0)
                    {
                        return tree;
                    }

                    open.Peek().Variations.Add(tree);
                }
                else
                {
                    // After the first variation only more variations or ')' may follow.
                    throw new SgfParseException($"Unexpected '{token.Text}': expected '(' or ')'.", token.Position);
                }
            }
        }

        // Reads "(" and the sequence after it.
        private void Open(Stack<OpenTree> open)
        {
            SgfToken token = Current;
            if (token.Kind != SgfTokenKind.OpenParen)
            {
                throw new SgfParseException($"Unexpected '{token.Text}': expected '('.", token.Position);
            }

            index++;
            var tree = new OpenTree(token.Position);
            open.Push(tree);
            if (AtEnd)
            {
                throw new SgfParseException("Game tree is not closed with ')'.", token.Position);
            }

            if (Current.Kind != SgfTokenKind.Semicolon)
            {
                throw new SgfParseException($"Unexpected '{Current.Text}': a game tree starts with a node ';'.", Current.Position);
            }

            while (!AtEnd && Current.Kind == SgfTokenKind.Semicolon)
            {
                index++;
                tree.Sequence.Add(ReadNode());
            }
        }

        private SgfNode ReadNode()
        {
            var properties = new List<SgfProperty>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (!AtEnd && Current.Kind == SgfTokenKind.Identifier)
            {
                SgfToken identifier = Current;
                index++;
                if (!seen.Add(identifier.Text))
                {
                    // FF[4]: "only one of each property is allowed per node".
                    throw new SgfParseException($"Property {identifier.Text} appears twice in one node.", identifier.Position);
                }

                var values = new List<string>();
                while (!AtEnd && Current.Kind == SgfTokenKind.Value)
                {
                    values.Add(Current.Text);
                    index++;
                }

                if (values.Count == 0)
                {
                    throw new SgfParseException($"Property {identifier.Text} has no value.", identifier.Position);
                }

                properties.Add(new SgfProperty(identifier.Text, values));
            }

            return new SgfNode(properties);
        }
    }

    private sealed class OpenTree(SgfPosition start)
    {
        public SgfPosition Start { get; } = start;

        public List<SgfNode> Sequence { get; } = [];

        public List<SgfGameTree> Variations { get; } = [];
    }
}
