using System.Text;

namespace GoEngine.Gtp;

internal sealed class GtpHost
{
    private readonly GtpEngine _engine;

    public GtpHost(GtpEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        _engine = engine;
    }

    // Reads commands until quit or the end of input, writing one response per command.
    public void Run(TextReader input, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        // Lines end at LF only: TextReader.ReadLine would also end one at a lone CR, which spec 3.1 removes.
        var line = new StringBuilder();
        for (int next = input.Read(); next != -1; next = input.Read())
        {
            if (next != '\n')
            {
                line.Append((char)next);
                continue;
            }

            // Stop right after the quit line, so nothing after it is read.
            if (!Answer(line.ToString(), output))
            {
                return;
            }

            line.Clear();
        }

        // A last line without LF is still a command.
        Answer(line.ToString(), output);
    }

    // Returns false once quit has been answered.
    private bool Answer(string line, TextWriter output)
    {
        if (GtpCommandParser.Parse(line) is not GtpCommand command)
        {
            return true;
        }

        output.Write(_engine.Execute(command));
        // A controller sends its next command only after reading this response.
        output.Flush();
        return !_engine.QuitRequested;
    }
}
