using System.Buffers.Binary;
using PipeABoo.Core.Loading;
using Xunit;

namespace PipeABoo.Core.Tests;

public sealed class FolderLoaderTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("pipe-a-boo-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void EmptyFolderHasNoMatchesOrIssues()
    {
        var load = FolderLoader.Load(folder);

        Assert.Equal(folder, load.Directory);
        Assert.Equal(0, load.MatchedCount);
        Assert.Empty(load.Records);
        Assert.Empty(load.Issues);
    }

    [Fact]
    public void MatchesOnlyTopLevelFilesWithWindowsStyleCaseInsensitivity()
    {
        WriteRecord("mar1.TMP");
        WriteRecord("MAR.tmp");
        WriteRecord("other.tmp");
        WriteRecord("xMAR1.tmp");
        WriteRecord("MAR1.tmp.bak");
        WriteRecord("MAR1.tmpx");
        Directory.CreateDirectory(PathInFolder("MARdir.tmp"));
        WriteRecord(Path.Combine("MARdir.tmp", "MARnested.tmp"));

        var load = FolderLoader.Load(folder);

        Assert.Equal(2, load.MatchedCount);
        Assert.Equal(new[] { "MAR.tmp", "mar1.TMP" }, load.Records.Select(row => row.SourceFile));
        Assert.Empty(load.Issues);
    }

    [Fact]
    public void MixedFolderPreservesGoodDataAndReportsTheBrokenFile()
    {
        File.WriteAllBytes(PathInFolder("MAR01.tmp"), [44, 0, 0]);
        string good = WriteRecord("MAR02.tmp", 1000);
        byte[] before = File.ReadAllBytes(good);
        DateTime written = File.GetLastWriteTimeUtc(good);

        var load = FolderLoader.Load(folder);

        Assert.Equal(2, load.MatchedCount);
        var row = Assert.Single(load.Records);
        Assert.Equal("MAR02.tmp", row.SourceFile);
        Assert.Equal(42u, row.Record.ProcessId);
        Assert.Equal(1000ul, row.Record.PerformanceCounter);
        Assert.Equal("X", row.Record.PipeName);
        Assert.Equal(new byte[] { 0xFF, 0, 0xAB }, row.Record.Payload);
        var issue = Assert.Single(load.Issues);
        Assert.Equal("MAR01.tmp", issue.SourceFile);
        Assert.Equal("Incomplete 12-byte recording header.", issue.Reason);
        Assert.Equal(before, File.ReadAllBytes(good));
        Assert.Equal(written, File.GetLastWriteTimeUtc(good));
    }

    [Fact]
    public void AllInvalidFilesAreReportedInFilenameOrder()
    {
        File.WriteAllBytes(PathInFolder("MARb.tmp"), new byte[12]);
        File.WriteAllBytes(PathInFolder("MARa.tmp"), []);

        var load = FolderLoader.Load(folder);

        Assert.Equal(2, load.MatchedCount);
        Assert.Empty(load.Records);
        Assert.Collection(load.Issues,
            a => Assert.Equal("MARa.tmp", a.SourceFile),
            b => Assert.Equal("MARb.tmp", b.SourceFile));
    }

    [Fact]
    public void SortsUnsignedCountersNumericallyAndKeepsTiedRecords()
    {
        WriteRecord("MARa.tmp", ulong.MaxValue);
        WriteRecord("MARz.tmp", 2);
        WriteRecord("MARd.tmp", 10);
        WriteRecord("MARb.tmp", 10);

        var load = FolderLoader.Load(folder);

        Assert.Equal(new[] { "MARz.tmp", "MARb.tmp", "MARd.tmp", "MARa.tmp" },
            load.Records.Select(row => row.SourceFile));
    }

    [Fact]
    public void AFileInUseDoesNotInterruptOtherRecords()
    {
        string locked = WriteRecord("MARlocked.tmp");
        WriteRecord("MARgood.tmp");
        using var handle = File.Open(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var load = FolderLoader.Load(folder);

        Assert.Equal(2, load.MatchedCount);
        Assert.Equal("MARgood.tmp", Assert.Single(load.Records).SourceFile);
        var issue = Assert.Single(load.Issues);
        Assert.Equal("MARlocked.tmp", issue.SourceFile);
        Assert.NotEmpty(issue.Reason);
        Assert.DoesNotContain(folder, issue.Reason);
    }

    [Fact]
    public void ReopeningReplacesRowsAndIssuesWithoutMutatingTheFirstResult()
    {
        string old = WriteRecord("MARold.tmp");
        string broken = PathInFolder("MARbad.tmp");
        File.WriteAllBytes(broken, []);
        var first = FolderLoader.Load(folder);

        File.Delete(old);
        File.Delete(broken);
        WriteRecord("MARnew.tmp");
        var second = FolderLoader.Load(folder);

        Assert.Equal("MARnew.tmp", Assert.Single(second.Records).SourceFile);
        Assert.Empty(second.Issues);
        Assert.Equal("MARold.tmp", Assert.Single(first.Records).SourceFile);
        Assert.Single(first.Issues);
    }

    [Fact]
    public void MissingDirectoryFailsInsteadOfReturningAnEmptyLoad()
    {
        Assert.Throws<DirectoryNotFoundException>(() => FolderLoader.Load(PathInFolder("missing")));
    }

    [Fact]
    public void CancellationDoesNotReplaceThePreviousResult()
    {
        WriteRecord("MARold.tmp");
        var previous = FolderLoader.Load(folder);
        var current = previous;
        WriteRecord("MARnew.tmp");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() =>
        {
            current = FolderLoader.Load(folder, cancellation.Token);
        });

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Same(previous, current);
        Assert.Single(current.Records);
    }

    private string PathInFolder(string name) => Path.Combine(folder, name);

    private string WriteRecord(string name, ulong counter = 1)
    {
        // PID 42, counter, UTF-16LE name "X" with terminator, three payload bytes.
        byte[] data = [42, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x58, 0, 0, 0, 0xFF, 0, 0xAB];
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(4), counter);
        string path = PathInFolder(name);
        File.WriteAllBytes(path, data);
        return path;
    }
}
