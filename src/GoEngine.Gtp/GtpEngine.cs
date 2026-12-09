using GoEngine.Core;

namespace GoEngine.Gtp;

internal sealed class GtpEngine
{
    private readonly Dictionary<string, Command> _commands = new(StringComparer.Ordinal);

    // genmove's default seed; fixed so that a session replays identically.
    public const int DefaultSeed = 20261127;

    public GtpEngine(IGoEngineFactory factory, int seed = DefaultSeed)
    {
        ArgumentNullException.ThrowIfNull(factory);

        Register("protocol_version", 0, _ => GtpResponse.Success("2"));
        Register("name", 0, _ => GtpResponse.Success("GoEngine"));
        // A fixed string: the informational version carries "+<commit sha>", so it changes with every build.
        Register("version", 0, _ => GtpResponse.Success("1.0"));
        Register("known_command", 1, args => GtpResponse.Success(_commands.ContainsKey(args[0]) ? "true" : "false"));
        Register("list_commands", 0, _ => GtpResponse.Success(ListCommands()));
        Register("quit", 0, _ =>
        {
            QuitRequested = true;
            return GtpResponse.Success("");
        });

        // Registered now so that the command list is complete; the game commands come next.
        foreach (string name in (string[])["boardsize", "komi"])
        {
            Register(name, 1, _ => throw new NotImplementedException());
        }

        Register("genmove", 1, _ => throw new NotImplementedException($"genmove, seed {seed}"));

        Register("play", 2, _ => throw new NotImplementedException());
        foreach (string name in (string[])["clear_board", "undo", "final_score", "showboard"])
        {
            Register(name, 0, _ => throw new NotImplementedException());
        }
    }

    public bool QuitRequested { get; private set; }

    // Returns the formatted response, id included.
    public string Execute(GtpCommand command)
    {
        return Dispatch(command).Format(command.Id);
    }

    private GtpResponse Dispatch(GtpCommand command)
    {
        // Command names are case-sensitive: spec 6 defines them in lower case only.
        if (!_commands.TryGetValue(command.Name, out Command? handler))
        {
            return GtpResponse.Failure("unknown command");
        }

        // Every command has a fixed argument count, so one check here covers all handlers.
        if (command.Args.Count != handler.ArgCount)
        {
            return GtpResponse.Failure("syntax error");
        }

        try
        {
            return handler.Run(command.Args);
        }
        catch (Exception exception)
        {
            // GTP3: no command may end the session; an unexpected error is just a failed command.
            return GtpResponse.Failure(exception.Message);
        }
    }

    private string ListCommands()
    {
        // Sorted, not in registration order: the output does not change when registrations are reordered.
        return string.Join('\n', _commands.Keys.Order(StringComparer.Ordinal));
    }

    private void Register(string name, int argCount, Func<IReadOnlyList<string>, GtpResponse> run)
    {
        _commands.Add(name, new Command(argCount, run));
    }

    private sealed record Command(int ArgCount, Func<IReadOnlyList<string>, GtpResponse> Run);
}
