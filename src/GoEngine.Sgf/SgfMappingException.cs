namespace GoEngine.Sgf;

/// <summary>A valid SGF game tree that does not describe a supported Go game.</summary>
/// <remarks>Separate from <see cref="SgfParseException"/>: the text was read, but its content is not supported.</remarks>
public sealed class SgfMappingException : Exception
{
    internal SgfMappingException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
