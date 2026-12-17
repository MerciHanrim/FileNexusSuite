using FileNexus.Core;
using static FileNexus.Core.FixChangeKind;

namespace FileNexus.Core.Tests;

public class FixChangesTests
{
    [Fact]
    public void Names_what_was_joined_split_and_removed()
    {
        var changes = FixChanges.Find("\n제목\n\n\n\n그는 천천히\n걸어갔다.\n끝이다.", "제목\n\n그는 천천히걸어갔다.\n\n끝이다.");
        Assert.Equal(
        [
            new(BlanksRemoved, 0, 1, 0, 0), new(BlanksRemoved, 3, 2, 2, 0), new(Joined, 5, 2, 2, 1), new(BlanksAdded, 7, 0, 3, 1),
        ], changes);
        Assert.Equal(2, FixChanges.Counterpart(changes, 6, fromResult: false));
        Assert.Equal(4, FixChanges.Counterpart(changes, 7, fromResult: false));
        Assert.Equal(1, FixChanges.Counterpart(changes, 0, fromResult: true));
    }

    [Fact]
    public void Follows_hyphens_and_split_lines()
    {
        Assert.Equal([new(Joined, 0, 2, 0, 1)], FixChanges.Find("a well-\nknown man", "a wellknown man"));
        Assert.Equal([new(Split, 0, 1, 0, 3)], FixChanges.Find("하나. 둘.", "하나.\n\n둘."));
        Assert.Empty(FixChanges.Find("같다\n\n같다", "같다\n\n같다"));
        Assert.Equal([new(Unknown, 1, 1, 1, 1)], FixChanges.Find("같다\n가", "같다\n나"));
    }

    [Fact]
    public void Everything_not_mentioned_is_unchanged_whatever_the_fixer_does()
    {
        var random = new Random(7);
        string[] parts = ["", "", "  ", "---", "* * *", "그는 말했다", "“네.”", "끝. ", "나갔다. 돌아왔다. 다시 나갔다.", "well-", "known", "Mr.", "a - b -", "\t들여쓰기", "-", "--", "　", "x\u0085", "Wait... no-", "lower case"];
        for (int n = 0; n < 5000; n++)
        {
            var text = string.Join('\n', Enumerable.Range(0, random.Next(0, 25)).Select(_ => parts[random.Next(parts.Length)]));
            var options = new LineFixOptions(random.Next(4) > 0, random.Next(4) > 0, random.Next(1, 4), random.Next(2) > 0, random.Next(2) > 0, random.Next(5, 30), (LanguageMode)random.Next(3));
            var result = (n % 2 == 0 ? LineFixer.Fix(text, options) : LineFixer.FixBulk(text, options)).Text;
            var changes = FixChanges.Find(text, result);
            Assert.DoesNotContain(changes, c => c.Kind == Unknown);

            var (a, b) = (text.Split('\n'), result.Split('\n'));
            var keptA = Enumerable.Range(0, a.Length).Where(i => !changes.Exists(c => i >= c.Line && i < c.Line + c.Count)).ToList();
            var keptB = Enumerable.Range(0, b.Length).Where(i => !changes.Exists(c => i >= c.ResultLine && i < c.ResultLine + c.ResultCount)).ToList();
            Assert.Equal(keptA.Select(i => string.IsNullOrWhiteSpace(a[i]) ? "" : a[i]), keptB.Select(i => string.IsNullOrWhiteSpace(b[i]) ? "" : b[i]));
            Assert.Equal(keptB, keptA.Select(i => FixChanges.Counterpart(changes, i, fromResult: false)));
            Assert.Equal(keptA, keptB.Select(i => FixChanges.Counterpart(changes, i, fromResult: true)));
        }
    }
}
