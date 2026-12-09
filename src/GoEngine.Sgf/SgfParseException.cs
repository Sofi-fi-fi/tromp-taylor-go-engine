namespace GoEngine.Sgf;

public sealed class SgfParseException : Exception
{
    internal SgfParseException(string message, SgfPosition position)
    {
        throw new NotImplementedException();
    }

    public int Offset => throw new NotImplementedException();

    public int Line => throw new NotImplementedException();

    public int Column => throw new NotImplementedException();
}
