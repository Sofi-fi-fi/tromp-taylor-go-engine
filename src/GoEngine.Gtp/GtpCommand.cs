namespace GoEngine.Gtp;

// Name is empty when the line holds only an id: the line still needs a response.
internal sealed record GtpCommand(int? Id, string Name, IReadOnlyList<string> Args);
