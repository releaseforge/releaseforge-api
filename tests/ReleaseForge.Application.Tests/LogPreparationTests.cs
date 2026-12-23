using ReleaseForge.Application.Deployments.Triage;

namespace ReleaseForge.Application.Tests;

public class LogPreparationTests
{
    [Fact]
    public void PrepareLines_KeepsOnlyTheLast120Lines()
    {
        var log = string.Join("\n", Enumerable.Range(1, 200).Select(i => $"line {i}"));

        var lines = LogPreparation.PrepareLines(log);

        Assert.Equal(120, lines.Count);
        Assert.Equal("line 81", lines[0]);
        Assert.Equal("line 200", lines[^1]);
    }

    [Fact]
    public void PrepareLines_DropsBlankLinesAndConsecutiveDuplicates()
    {
        var log = "start\n\nstep 1\nstep 1\nstep 1\n   \nstep 2\nstep 1\nend";

        var lines = LogPreparation.PrepareLines(log);

        Assert.Equal(new[] { "start", "step 1", "step 2", "step 1", "end" }, lines);
    }

    [Fact]
    public void PrepareLines_HandlesWindowsLineEndingsAndEmptyLogs()
    {
        Assert.Equal(new[] { "a", "b" }, LogPreparation.PrepareLines("a\r\n\r\nb\r\n"));
        Assert.Empty(LogPreparation.PrepareLines(null));
        Assert.Empty(LogPreparation.PrepareLines("   "));
    }

    [Fact]
    public void PrepareText_JoinsThePreparedLines()
    {
        var text = LogPreparation.PrepareText("a\n\nb\nb");

        Assert.Equal("a\nb", text);
    }
}
