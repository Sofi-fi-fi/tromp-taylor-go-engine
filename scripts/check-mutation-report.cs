// File-based apps default to PublishAot=true, which references Microsoft.DotNet.ILCompiler 10.0.0; NuGet audit
// flags that package (GHSA-p3jp-9v83-76w9) and TreatWarningsAsErrors turns it into a build error. The checker
// is only run, never published, so AOT is off instead of silencing the audit.
#:property PublishAot=false

// Checks one Stryker.NET JSON report against the accepted-survivor allowlist; called by scripts/mutation.sh
// after each project's run, from the repo root:
//   dotnet run scripts/check-mutation-report.cs -- <project> <report.json> <allowlist.json> <classes.md> <stryker-exit>
// Prints the summary line, every Timeout mutant, every allowlist mismatch and every Ignored mutant with a reason
// other than Stryker's "block already covered" filter, each with its current file:line.
// Exit code: 0 if the report matches the allowlist, has scored mutants and no other Ignored reason; 1 otherwise;
// 2 on bad usage.
//
// Why a file-based C# app: the report needs real JSON parsing (jq is not in Git Bash on Windows), and
// System.Text.Json ships with the SDK the repo already pins, so CI and local runs need nothing extra.
// It lives in scripts/, outside every project directory and GoEngine.slnx, so the solution build and
// scripts/loc.sh (src/ only) do not see it.
//
// Matching rules and why:
// - Key: project, file (repo-relative), mutator name, original text of the mutated span, replacement.
//   No line numbers: an edit above a survivor must not invalidate the list. The original text comes from
//   the source embedded in the report, cut out by the mutant's location, so it is the code Stryker mutated.
// - Whitespace in original and replacement is collapsed to single spaces, so reformatting does not count
//   as a new survivor.
// - Equal keys (e.g. the same message in two methods of one file) are matched by count.
// - An allowlist entry is satisfied by a Survived, NoCoverage or Timeout mutant with its key. A slow survivor
//   can time out on a loaded machine (CI runners are slower than a laptop), and a timed-out survivor is not
//   a killed one, so its entry must not fail as "no longer present". Each such mutant gets an info line.
//   A Timeout without an entry stays a detected mutant; only Survived and NoCoverage can be "not in allowlist".
// - Each entry's class must be one of the classes listed under "## Classes" in <classes.md>
//   (docs/mutation-survivors.md), so the reasons stay in one place and an entry cannot invent a class.
// - Entries of other projects are validated but not matched: each run checks only its own project.
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

if (args.Length != 5 || !int.TryParse(args[4], out int strykerExit))
{
    Console.Error.WriteLine("usage: check-mutation-report.cs <project> <report.json> <allowlist.json> <classes.md> <stryker-exit>");
    return 2;
}

string project = args[0];
string root = Directory.GetCurrentDirectory();
bool failed = false;

HashSet<string> classes = ReadClasses(args[3]);
if (classes.Count == 0)
{
    Console.WriteLine($"ERROR: no classes found under '## Classes' in {args[3]}.");
    failed = true;
}

List<Entry> allowlist = ReadAllowlist(args[2]);
foreach (Entry e in allowlist)
{
    string problem = Validate(e, classes, root);
    if (problem.Length > 0)
    {
        Console.WriteLine($"ERROR: allowlist entry {Describe(e)}: {problem}");
        failed = true;
    }
}

Dictionary<string, int> counts = [];
List<Mutant> survivors = [];
List<Mutant> timeouts = [];
using (JsonDocument report = JsonDocument.Parse(File.ReadAllText(args[1])))
{
    foreach (JsonProperty file in report.RootElement.GetProperty("files").EnumerateObject())
    {
        string path = Path.GetRelativePath(root, file.Name).Replace('\\', '/');
        string[] lines = file.Value.GetProperty("source").GetString()!.Split('\n');
        foreach (JsonElement m in file.Value.GetProperty("mutants").EnumerateArray())
        {
            string status = m.GetProperty("status").GetString()!;
            counts[status] = counts.GetValueOrDefault(status) + 1;
            int line = m.GetProperty("location").GetProperty("start").GetProperty("line").GetInt32();
            string mutator = m.GetProperty("mutatorName").GetString()!;
            if (status == "Timeout")
            {
                Console.WriteLine($"timeout: {path}:{line} {mutator}");
                timeouts.Add(new Mutant(KeyOf(project, path, mutator, m, lines), line, status));
            }
            else if (status == "Ignored")
            {
                // Ignored mutants leave the score. Since/baseline, [ExcludeFromCodeCoverage] and disable comments all
                // produce them, so allowing only Stryker's own "block already covered" optimisation closes every
                // source at once. The text is what Stryker 5.1.0 writes; the version is pinned, and an upgrade that
                // rewords it fails here loudly instead of silently accepting a new reason.
                string reason = m.TryGetProperty("statusReason", out JsonElement sr) ? sr.GetString() ?? "" : "";
                if (reason != BlockAlreadyCovered)
                {
                    Console.WriteLine($"IGNORED FOR ANOTHER REASON: {path}:{line} {mutator}: {reason}");
                    failed = true;
                }
            }
            else if (status is "Survived" or "NoCoverage")
            {
                survivors.Add(new Mutant(KeyOf(project, path, mutator, m, lines), line, status));
            }
        }
    }
}

int killed = counts.GetValueOrDefault("Killed");
int timeout = counts.GetValueOrDefault("Timeout");
int survived = counts.GetValueOrDefault("Survived");
int noCoverage = counts.GetValueOrDefault("NoCoverage");
int scored = killed + timeout + survived + noCoverage;
string score = scored == 0 ? "n/a" : (100.0 * (killed + timeout) / scored).ToString("F2", CultureInfo.InvariantCulture) + "%";
string others = string.Concat(counts
    .Where(c => c.Key is not ("Killed" or "Timeout" or "Survived" or "NoCoverage" or "CompileError" or "Ignored"))
    .Select(c => $", {c.Key} {c.Value}"));

// A scored set of 0 would make any threshold meaningless (e.g. a project path typo): an error, not a pass.
if (scored == 0)
{
    Console.WriteLine($"ERROR: {project}: 0 scored mutants (killed + timeout + survived + no coverage).");
    failed = true;
}

Dictionary<Key, int> accepted = allowlist
    .Where(e => e.Project == project)
    .GroupBy(e => new Key(e.Project, e.File, e.Mutator, Normalise(e.Original), Normalise(e.Replacement)))
    .ToDictionary(g => g.Key, g => g.Count());
Dictionary<Key, List<Mutant>> found = survivors.GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.ToList());
Dictionary<Key, List<Mutant>> timedOut = timeouts.GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.ToList());

foreach (Key key in found.Keys.Union(accepted.Keys))
{
    List<Mutant> here = found.GetValueOrDefault(key) ?? [];
    int allowed = accepted.GetValueOrDefault(key);

    // Entries left over after the survivors are filled by timed-out mutants of the same key, if any.
    List<Mutant> standIns = [.. (timedOut.GetValueOrDefault(key) ?? []).Take(Math.Max(0, allowed - here.Count))];
    foreach (Mutant t in standIns)
    {
        Console.WriteLine($"info: allowlisted survivor timed out: {t.Key.File}:{t.Line} {Describe(t.Key)}");
    }

    here = [.. here, .. standIns];
    if (here.Count > allowed)
    {
        // Equal keys cannot be told apart, so every occurrence is listed.
        foreach (Mutant s in here)
        {
            Console.WriteLine($"NOT IN ALLOWLIST ({here.Count} found, {allowed} accepted): {s.Key.File}:{s.Line} {s.Status} {Describe(s.Key)}");
        }
        Console.WriteLine("  entry: " + JsonSerializer.Serialize(
            new Entry(key.Project, key.File, key.Mutator, key.Original, key.Replacement, "?"), PrintOptions));
        failed = true;
    }
    else if (here.Count < allowed)
    {
        string lines = here.Count == 0 ? "none" : string.Join(", ", here.Select(s => $"{s.Key.File}:{s.Line}"));
        Console.WriteLine($"NO LONGER PRESENT ({allowed} accepted, {here.Count} found; current: {lines}): {key.File} {Describe(key)}");
        failed = true;
    }
}

Console.WriteLine($"{project}: score {score}, killed {killed}, survived {survived}, timeout {timeout}, no coverage {noCoverage}, " +
    $"compile errors {counts.GetValueOrDefault("CompileError")}, ignored {counts.GetValueOrDefault("Ignored")}{others} " +
    $"(stryker exit {strykerExit}, allowlist {(failed ? "FAILED" : "ok")})");
return failed ? 1 : 0;

static HashSet<string> ReadClasses(string markdown)
{
    HashSet<string> result = [];
    bool inClasses = false;
    foreach (string line in File.ReadLines(markdown))
    {
        if (line.StartsWith("## ", StringComparison.Ordinal))
        {
            inClasses = line == "## Classes";
        }
        else if (inClasses && Regex.Match(line, @"^- \*\*(.+?)\*\*") is { Success: true } m)
        {
            result.Add(m.Groups[1].Value);
        }
    }

    return result;
}

static List<Entry> ReadAllowlist(string path)
{
    JsonSerializerOptions options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // A misspelt or missing field must fail loudly instead of silently never matching.
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };
    return JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path), options) ?? [];
}

static string Validate(Entry e, HashSet<string> classes, string root)
{
    if (!classes.Contains(e.Class))
    {
        return $"class '{e.Class}' is not listed in the docs";
    }

    if (!e.File.StartsWith($"src/{e.Project}/", StringComparison.Ordinal) || !File.Exists(Path.Combine(root, e.File)))
    {
        return $"file '{e.File}' is not an existing file under src/{e.Project}/";
    }

    return e.Mutator.Length == 0 || Normalise(e.Original).Length == 0 ? "mutator and original must not be empty" : "";
}

static Key KeyOf(string project, string path, string mutator, JsonElement mutant, string[] lines)
{
    JsonElement start = mutant.GetProperty("location").GetProperty("start");
    JsonElement end = mutant.GetProperty("location").GetProperty("end");
    string original = Cut(lines, start.GetProperty("line").GetInt32(), start.GetProperty("column").GetInt32(),
        end.GetProperty("line").GetInt32(), end.GetProperty("column").GetInt32());
    string replacement = mutant.TryGetProperty("replacement", out JsonElement r) ? r.GetString() ?? "" : "";
    return new Key(project, path, mutator, Normalise(original), Normalise(replacement));
}

// Stryker locations are 1-based; the end column is exclusive.
static string Cut(string[] lines, int startLine, int startColumn, int endLine, int endColumn)
{
    string Line(int n) => lines[n - 1].TrimEnd('\r');
    if (startLine == endLine)
    {
        return Line(startLine)[(startColumn - 1)..(endColumn - 1)];
    }

    StringBuilder text = new(Line(startLine)[(startColumn - 1)..]);
    for (int n = startLine + 1; n < endLine; n++)
    {
        text.Append('\n').Append(Line(n));
    }

    return text.Append('\n').Append(Line(endLine)[..(endColumn - 1)]).ToString();
}

static string Normalise(string text)
{
    return Regex.Replace(text, @"\s+", " ").Trim();
}

static string Describe(object key)
{
    return key switch
    {
        Key k => $"{k.Mutator}: {k.Original} -> {k.Replacement}",
        Entry e => $"{e.Project} {e.File} {e.Mutator}: {e.Original} -> {e.Replacement}",
        _ => key.ToString() ?? "",
    };
}

internal partial class Program
{
    private const string BlockAlreadyCovered = "Removed by block already covered filter";

    // Prints a suggested entry in the allowlist's own format; relaxed escaping keeps quotes and > readable.
    private static readonly JsonSerializerOptions PrintOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

internal sealed record Key(string Project, string File, string Mutator, string Original, string Replacement);

internal sealed record Mutant(Key Key, int Line, string Status);

internal sealed record Entry(string Project, string File, string Mutator, string Original, string Replacement, string Class);
