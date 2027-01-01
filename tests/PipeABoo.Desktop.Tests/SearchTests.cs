using PipeABoo.Core.Models;
using PipeABoo.Desktop.ViewModels;
using Xunit;

namespace PipeABoo.Desktop.Tests;

public class SearchTests
{
    private static readonly LoadedRecord A = new("MAR1.tmp", new(42, 10, "Studio.Sync", [0x41]));
    private static readonly LoadedRecord B = new("MAR2.tmp", new(420, 11, "sync.worker", [0x42]));
    private static readonly LoadedRecord C = new("MAR3.tmp", new(42, 12, "Queue.État", []));
    private static readonly LoadedRecord D = new("MAR4.tmp", new(7, 13, "channel-42", []));
    private static FolderLoad Folder => new("demo", [A, B, C, D], [new("bad.tmp", "Bad header")]);

    private static MainViewModel Open()
    {
        var vm = new MainViewModel();
        vm.Replace(Folder);
        return vm;
    }

    [Theory]
    [InlineData("  SyNc  ", "MAR1.tmp,MAR2.tmp")]
    [InlineData("éTAT", "MAR3.tmp")]
    [InlineData("42", "MAR1.tmp,MAR3.tmp,MAR4.tmp")]
    [InlineData("420", "MAR2.tmp")]
    [InlineData("0042", "MAR1.tmp,MAR3.tmp")]
    [InlineData("+42", "")]
    [InlineData("0x2A", "")]
    [InlineData("MAR1.tmp", "")]
    [InlineData("   ", "MAR1.tmp,MAR2.tmp,MAR3.tmp,MAR4.tmp")]
    public void MatchesOnlyPipeSubstringOrWholeDecimalPid(string text, string expected)
    {
        var vm = Open();
        vm.SearchText = text;
        Assert.Equal(expected, string.Join(",", vm.Rows.Select(r => r.SourceFile)));
        Assert.Equal(1, vm.SkippedCount);
        Assert.False(vm.CanClear);
    }

    [Fact]
    public void PidBoundariesDoNotWrapOrMatchByPrefix()
    {
        var vm = Open();
        var zero = new LoadedRecord("zero", new(0, 1, "a", []));
        var max = new LoadedRecord("max", new(uint.MaxValue, 2, "b", []));
        vm.Replace(new FolderLoad("limits", [zero, max], []));
        vm.SearchText = "4294967296";
        Assert.Empty(vm.Rows);
        vm.SearchText = "0";
        Assert.Same(zero, Assert.Single(vm.Rows));
        vm.SearchText = "4294967295";
        Assert.Same(max, Assert.Single(vm.Rows));
        vm.SearchText = "429496729";
        Assert.Empty(vm.Rows);
    }

    [Fact]
    public void EditingAndClearingSearchStartsFromTheSameFilteredRows()
    {
        var vm = Open();
        vm.Selected = B;
        vm.Filter(FilterAction.ExcludePid);
        vm.SearchText = "sync";
        Assert.Same(A, Assert.Single(vm.Rows));
        vm.SearchText = "queue";
        Assert.Same(C, Assert.Single(vm.Rows));
        vm.SearchText = "missing";
        Assert.Empty(vm.Rows);
        Assert.Contains("search", vm.RecordsHint, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("0 of 4 records", vm.RowSummary);
        vm.SearchText = "";
        Assert.True(vm.CanClear);
        Assert.Equal(new[] { A, C, D }, vm.Rows);
        Assert.Empty(vm.RecordsHint);
        Assert.False(vm.HasSearch);
    }

    [Fact]
    public void AFilterAddedDuringSearchAppliesToTheFullFilteredSet()
    {
        var vm = Open();
        vm.SearchText = "sync";
        vm.Selected = A;
        vm.Filter(FilterAction.IncludePid);
        Assert.Same(A, Assert.Single(vm.Rows));
        vm.SearchText = "";
        Assert.Equal(new[] { A, C }, vm.Rows);
        vm.Filter(FilterAction.ExcludePipe);
        vm.SearchText = "queue";
        Assert.Same(C, Assert.Single(vm.Rows));
        vm.SearchText = "";
        Assert.Same(C, Assert.Single(vm.Rows));
    }

    [Fact]
    public void ClearFiltersLeavesTheSearchActive()
    {
        var vm = Open();
        vm.Selected = A;
        vm.Filter(FilterAction.IncludePipe);
        vm.SearchText = "SYNC";
        vm.ClearFilters();
        Assert.Equal("SYNC", vm.SearchText);
        Assert.Equal(new[] { A, B }, vm.Rows);
        Assert.False(vm.CanClear);
        Assert.True(vm.HasSearch);
    }

    [Fact]
    public void BackKeepsSearchAndHiddenSelectionsAreNotResurrected()
    {
        var vm = Open();
        vm.SetSelection([B, A]);
        vm.SearchText = "sync";
        Assert.True(vm.CanCompare);
        vm.Compare();
        Assert.Same(B, vm.Comparison!.Left);
        vm.Back();
        Assert.Equal("sync", vm.SearchText);
        Assert.Equal(new[] { B, A }, vm.Selection);
        vm.SearchText = "studio";
        Assert.False(vm.CanCompare);
        Assert.Same(A, Assert.Single(vm.Selection));
        Assert.Equal("41", Assert.Single(vm.Bytes).Hex);
        vm.SearchText = "";
        Assert.Same(A, Assert.Single(vm.Selection));
        vm.SearchText = "nothing";
        Assert.Empty(vm.Selection);
        Assert.Empty(vm.Bytes);
    }

    [Fact]
    public async Task FailedOrCancelledLoadsKeepSearchAndSuccessfulReplacementClearsIt()
    {
        var pending = new TaskCompletionSource<FolderLoad>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new MainViewModel((path, token) => path switch
        {
            "bad" => Task.FromException<FolderLoad>(new IOException()),
            "slow" => pending.Task.WaitAsync(token),
            _ => Task.FromResult(new FolderLoad("new", [C], []))
        });
        Assert.False(vm.CanSearch);
        vm.Replace(Folder);
        Assert.True(vm.CanSearch);
        vm.SearchText = "worker";
        var opening = vm.OpenFolderAsync("slow");
        vm.CancelLoad();
        Assert.False(await opening);
        Assert.Equal("worker", vm.SearchText);
        await Assert.ThrowsAsync<IOException>(() => vm.OpenFolderAsync("bad"));
        Assert.Equal("worker", vm.SearchText);
        Assert.Same(B, Assert.Single(vm.Rows));
        Assert.True(await vm.OpenFolderAsync("new"));
        Assert.Empty(vm.SearchText);
        Assert.Same(C, Assert.Single(vm.Rows));
        vm.Replace(new FolderLoad("empty", [], []));
        Assert.False(vm.CanSearch);
        Assert.Contains("No MAR", vm.RecordsHint);
    }

    [Fact]
    public void EmptySearchResultsCanAlwaysBeClearedAndNotifyTheView()
    {
        var vm = Open();
        var changes = new List<string?>();
        vm.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        vm.SearchText = "absent";
        Assert.True(vm.CanSearch);
        Assert.True(vm.HasSearch);
        foreach (string property in new[] { "SearchText", "HasSearch", "Rows", "RowSummary", "RecordsHint" })
            Assert.Contains(property, changes);
        vm.SearchText = "";
        Assert.Equal(4, vm.Rows.Count);
        Assert.Equal("4 of 4 records", vm.RowSummary);
    }
}
