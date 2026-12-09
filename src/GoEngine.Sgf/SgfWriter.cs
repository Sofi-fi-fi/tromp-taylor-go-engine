using System.Text;

namespace GoEngine.Sgf;

/// <summary>Writes game trees as compact SGF FF[4] text that <see cref="SgfParser"/> reads back unchanged.</summary>
/// <remarks>
/// No line breaks or spaces are added, so the output depends only on the tree. One
/// <see cref="StringBuilder"/> for the whole text keeps writing linear in its length.
/// </remarks>
public static class SgfWriter
{
    /// <summary>Writes every game tree, one after another without separators.</summary>
    public static string Write(SgfCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);

        var text = new StringBuilder();
        foreach (SgfGameTree tree in collection.GameTrees)
        {
            Append(text, tree);
        }

        return text.ToString();
    }

    /// <summary>Writes one game tree.</summary>
    public static string Write(SgfGameTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var text = new StringBuilder();
        Append(text, tree);
        return text.ToString();
    }

    // An explicit stack instead of recursion, so a deeply nested tree cannot overflow the stack;
    // null on the stack marks the ')' of a tree whose variations are written.
    private static void Append(StringBuilder text, SgfGameTree root)
    {
        var pending = new Stack<SgfGameTree?>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            SgfGameTree? tree = pending.Pop();
            if (tree is null)
            {
                text.Append(')');
                continue;
            }

            text.Append('(');
            foreach (SgfNode node in tree.Sequence)
            {
                AppendNode(text, node);
            }

            pending.Push(null);
            for (int i = tree.Variations.Count - 1; i >= 0; i--)
            {
                pending.Push(tree.Variations[i]);
            }
        }
    }

    private static void AppendNode(StringBuilder text, SgfNode node)
    {
        text.Append(';');
        foreach (SgfProperty property in node.Properties)
        {
            text.Append(property.Identifier);
            foreach (string value in property.Values)
            {
                text.Append('[');
                AppendEscaped(text, value);
                text.Append(']');
            }
        }
    }

    // Escapes exactly "\" and "]": an unescaped "]" would end the value, and an unescaped "\"
    // would escape the next character (or the closing bracket after a trailing "\"). Line breaks
    // are written as-is; the parser keeps them as-is, so they round-trip without escaping.
    private static void AppendEscaped(StringBuilder text, string value)
    {
        foreach (char c in value)
        {
            if (c is '\\' or ']')
            {
                text.Append('\\');
            }

            text.Append(c);
        }
    }
}
