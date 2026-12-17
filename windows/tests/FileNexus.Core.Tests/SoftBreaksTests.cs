using FileNexus.Core;

namespace FileNexus.Core.Tests;

public class SoftBreaksTests
{
    [Fact]
    public void Breaks_are_invisible_outside_the_display()
    {
        var random = new Random(5);
        string[] parts = ["가", "나다 ", "😀", "👨‍👩‍👧", "word ", "é", "긴글자열없음"];
        for (int n = 0; n < 60; n++)
        {
            var text = string.Join('\n', Enumerable.Range(0, random.Next(1, 8)).Select(_ =>
                string.Concat(Enumerable.Range(0, random.Next(4) == 0 ? random.Next(9000) : random.Next(5)).Select(_ => parts[random.Next(n % 2 == 0 ? parts.Length : 1)]))));
            var shown = SoftBreaks.Add(text);
            Assert.Equal(text, SoftBreaks.Remove(shown));
            Assert.True(shown.Split('\n', '\r').All(l => l.Length <= 4000));

            var breaks = new SoftBreaks(shown);
            for (int k = 0; k < 50 && text.Length > 0; k++)
            {
                int at = random.Next(text.Length), there = breaks.ShownOffset(at);
                Assert.Equal(text[at], shown[there]);
                int line = text[..at].Count(c => c == '\n'), shownLine = shown[..there].Count(c => c is '\n' or '\r');
                Assert.Equal(line, breaks.RealLine(shownLine));
                int first = breaks.ShownLine(line);
                Assert.Equal(line, breaks.RealLine(first));
                Assert.True(first == 0 || breaks.RealLine(first - 1) == line - 1);
            }
        }
    }

    [Fact]
    public void Keeps_real_line_ends()
    {
        Assert.Equal("a\nb\nc", SoftBreaks.Add("a\r\nb\rc"));
        Assert.Equal("a\nbc", SoftBreaks.Remove("a\r\nb\rc"));
        var breaks = new SoftBreaks("a\r\nb\rc");
        Assert.Equal([0, 2, 3, 5], Enumerable.Range(0, 4).Select(breaks.ShownOffset));
        Assert.Equal([0, 1, 1], Enumerable.Range(0, 3).Select(breaks.RealLine));
    }
}
