namespace GoEngine.Gtp;

// What a handler returns; only Format writes the '=' or '?' marker.
internal readonly record struct GtpResponse(bool IsSuccess, string Text)
{
    public static GtpResponse Success(string text) => new(true, text);

    public static GtpResponse Failure(string message) => new(false, message);

    public string Format(int? id)
    {
        throw new NotImplementedException();
    }
}
