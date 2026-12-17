// Runs core operations for compare.py: one JSON request per stdin line, one JSON reply per stdout line.
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FileNexus.Core;

var utf8 = new UTF8Encoding(false);
using var input = new StreamReader(Console.OpenStandardInput(), utf8);
using var output = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true };

while (await input.ReadLineAsync() is { } line)
{
    var q = JsonNode.Parse(line)!;
    var watch = Stopwatch.StartNew();
    JsonNode? result;
    string? error = null;
    try { result = Run(q); }
    catch (Exception e) { result = null; error = $"{e.GetType().Name}: {e.Message}"; }
    output.WriteLine(new JsonObject { ["r"] = result, ["e"] = error, ["ms"] = watch.Elapsed.TotalMilliseconds }.ToJsonString());
}

static string S(JsonNode q, string k) => q[k]?.GetValue<string>() ?? "";
static bool B(JsonNode q, string k) => q[k]?.GetValue<bool>() ?? false;
static int N(JsonNode q, string k) => q[k]?.GetValue<int>() ?? 0;
static string[] A(JsonNode q, string k) => q[k].Deserialize<string[]>()!;
static JsonNode? J<T>(T value) => JsonSerializer.SerializeToNode(value);
static JsonNode? Pairs(List<RenamePair> p) => J(p.Select(x => new[] { x.Path, x.NewName }));

static JsonNode? Run(JsonNode q)
{
    switch (S(q, "op"))
    {
        case "detect": { var d = TextEncodings.Detect(S(q, "path")); return J(new object[] { d.Name, d.Confidence }); }
        case "readsafe":
        {
            var r = TextEncodings.ReadSafe(S(q, "path"));
            return J(new { r.Text, r.Encoding, r.Lossy, r.TotalFailures, Failures = r.Failures.Select(f => new object[] { f.BytePosition, f.BadBytesHex, f.Line, f.Column, f.Context }) });
        }
        case "compat": { var c = TextEncodings.CheckCompat(S(q, "text"), S(q, "enc")); return J(new object[] { c.Lossy, c.DistinctBad, c.TotalBad, c.TotalChars }); }
        case "fix":
        {
            var o = new LineFixOptions(B(q, "mid"), B(q, "blank"), N(q, "max"), B(q, "sep"), B(q, "split"), N(q, "width"),
                S(q, "lang") switch { "ko" => LanguageMode.Korean, "en" => LanguageMode.English, _ => LanguageMode.Auto });
            var r = B(q, "bulk") ? LineFixer.FixBulk(S(q, "text"), o) : LineFixer.Fix(S(q, "text"), o);
            return J(new object[] { r.Text, r.JoinedLines, r.RemovedBlanks });
        }
        case "bulk":
        {
            var r = BulkFixer.Run([.. A(q, "files")], S(q, "out"), B(q, "keep"), new(Language: LanguageMode.Auto, BlankLineAfterSentence: B(q, "sep"), SplitLongLines: B(q, "split")), true, s => s);
            return J(r.Select(f => f.Outcome.ToString()));
        }
        case "doc": return DocumentReader.Read(S(q, "path"), q["enc"] is null ? "utf-8" : S(q, "enc"));
        case "epub2txt":
        {
            var (text, n) = EpubConverter.ToText(S(q, "path"), new(B(q, "titles"), B(q, "separator"), B(q, "trim")));
            return J(new object[] { text, n });
        }
        case "txt2epub":
            return EpubConverter.FromText(S(q, "path"), S(q, "out"), new(S(q, "title"), S(q, "author"), "ko", S(q, "enc"),
                S(q, "mode") switch { "separator" => ChapterMode.Separator, "emptylines" => ChapterMode.EmptyLines, _ => ChapterMode.Single }));
        case "rmtag": return NameRules.RemoveTag(S(q, "name"), Enum.Parse<TagPosition>(S(q, "pos"), true), q["tag"]?.GetValue<string>());
        case "addtag":
            return NameRules.AddTag(S(q, "name"), S(q, "tag"), S(q, "fmt"), Enum.Parse<TagPosition>(S(q, "pos"), true),
                B(q, "skip"), B(q, "after"), B(q, "before"));
        case "depad": return NameRules.RemoveLeadingZeros(S(q, "name"));
        case "sort": return J(A(q, "names").Order(NaturalNameComparer.Instance));
        case "smart": return Pairs(NameRules.SmartNumbers([A(q, "names")], S(q, "pfx"), S(q, "sfx"), q["strip"]?.GetValue<string>()));
        case "seq":
            return Pairs(NameRules.Sequential(q["groups"].Deserialize<string[][]>()!, N(q, "start"), q["digits"]?.GetValue<int>(),
                B(q, "reset"), B(q, "keep"), S(q, "pfx"), S(q, "sfx"), S(q, "sep")));
        case "files":
            return Pairs(NameRules.NumberFiles(q["groups"].Deserialize<string[][]>()!.Select(g => (Path.GetDirectoryName(g[0])!, (IReadOnlyList<string>)g)),
                N(q, "start"), N(q, "digits"), S(q, "sep"), q["custom"]?.GetValue<string>()));
        default: throw new ArgumentException("unknown op");
    }
}
