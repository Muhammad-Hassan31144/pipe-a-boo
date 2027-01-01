using PipeABoo.Core.Models;
using PipeABoo.Desktop.ViewModels;
using Xunit;

namespace PipeABoo.Desktop.Tests;

public class ResponsiveInspectorTests
{
    private static readonly LoadedRecord A = new("MAR1.tmp", new(42, 1, "sync", [0x41]));
    private static readonly LoadedRecord B = new("MAR2.tmp", new(43, 2, "worker", []));
    private static readonly ImportIssue Bad = new("MAR3.tmp", "Incomplete header.");
    private static FolderLoad Pair => new("pair", [A, B], [Bad]);

    [Fact]
    public void InitialEmptyInvalidAndFilteredViewsExplainWhatToDo()
    {
        var vm = new MainViewModel();
        Assert.Contains("Open", vm.RecordsHint);
        vm.Replace(new FolderLoad("empty", [], []));
        Assert.Contains("MAR*.tmp", vm.RecordsHint);
        vm.Replace(new FolderLoad("invalid", [], [Bad]));
        Assert.Contains("Skipped files", vm.RecordsHint);
        vm.Replace(new FolderLoad("single", [A], []));
        Assert.Empty(vm.RecordsHint);
        vm.Selected = A;
        vm.Filter(FilterAction.ExcludePid);
        Assert.Contains("Clear filters", vm.RecordsHint);
        vm.ClearFilters();
        Assert.Empty(vm.RecordsHint);
    }

    [Fact]
    public void FilteredCountDoesNotChangeTheFolderIssueCount()
    {
        var vm = new MainViewModel();
        vm.Replace(Pair);
        Assert.Equal("2 of 2 records", vm.RowSummary);
        Assert.Equal(1, vm.SkippedCount);
        Assert.Contains("Select", vm.PayloadHint);
        vm.Selected = A;
        Assert.Equal("1 byte", vm.PayloadSizeText);
        Assert.Empty(vm.PayloadHint);
        vm.Filter(FilterAction.ExcludePid);
        Assert.Equal("1 of 2 records", vm.RowSummary);
        Assert.Equal(1, vm.SkippedCount);
        Assert.Empty(vm.PayloadSizeText);
        vm.Selected = B;
        Assert.Equal("0 bytes", vm.PayloadSizeText);
        Assert.Contains("empty", vm.PayloadHint);
    }

    [Fact]
    public async Task ASlowLoadCannotOverwriteANewerFolderOrItsSelection()
    {
        var old = Pending();
        CancellationToken oldToken = default;
        var vm = new MainViewModel((path, token) =>
        {
            if (path != "old") return Task.FromResult(Pair);
            oldToken = token;
            return old.Task; // Simulate a read that outlives cancellation.
        });
        var first = vm.OpenFolderAsync("old");
        Assert.True(vm.IsLoading);
        Assert.Equal("old", vm.PendingFolder);
        Assert.True(await vm.OpenFolderAsync("pair"));
        Assert.True(oldToken.IsCancellationRequested);
        vm.Selected = A;
        vm.Filter(FilterAction.IncludePid);
        old.SetResult(new FolderLoad("old", [B], []));
        Assert.False(await first);
        Assert.Equal("pair", vm.DirectoryPath);
        Assert.Same(A, Assert.Single(vm.Rows));
        Assert.Same(A, vm.Selected);
        Assert.True(vm.CanClear);
        Assert.Equal(1, vm.SkippedCount);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task AStaleErrorCannotDismissANewerLoad()
    {
        var older = Pending();
        var newer = Pending();
        var vm = new MainViewModel((path, _) => path == "a" ? older.Task : newer.Task);
        var first = vm.OpenFolderAsync("a");
        var second = vm.OpenFolderAsync("b");
        older.SetException(new IOException("Stale error"));
        Assert.False(await first);
        Assert.True(vm.IsLoading);
        Assert.Equal("b", vm.PendingFolder);
        newer.SetResult(new FolderLoad("b", [B], []));
        Assert.True(await second);
        Assert.Equal("b", vm.DirectoryPath);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task CancelKeepsOldRowsFiltersAndPayloadEvenAfterALateSuccess()
    {
        var delayed = Pending();
        var vm = new MainViewModel((_, _) => delayed.Task);
        vm.Replace(Pair);
        vm.Selected = A;
        vm.Filter(FilterAction.IncludePid);
        var pending = vm.OpenFolderAsync("other");
        Assert.Equal("pair", vm.DirectoryPath);
        vm.CancelLoad();
        Assert.False(vm.IsLoading);
        delayed.SetResult(new FolderLoad("other", [], []));
        Assert.False(await pending);
        Assert.Equal("pair", vm.DirectoryPath);
        Assert.Same(A, Assert.Single(vm.Rows));
        Assert.Single(vm.Bytes);
        Assert.True(vm.CanClear);
    }

    [Fact]
    public async Task CooperativeCancellationDoesNotSurfaceAsAnError()
    {
        var delayed = Pending();
        var vm = new MainViewModel((_, token) => delayed.Task.WaitAsync(token));
        var pending = vm.OpenFolderAsync("slow");
        vm.CancelLoad();
        Assert.False(await pending);
        Assert.Empty(vm.DirectoryPath);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task ActualFolderImportResetsOldStateAndNotifiesTheView()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllBytes(Path.Combine(folder.FullName, "MAR1.tmp"),
                [42, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0x41, 0, 0, 0, 1, 2]);
            File.WriteAllBytes(Path.Combine(folder.FullName, "MAR2.tmp"), [0]);
            var vm = new MainViewModel();
            vm.Replace(Pair);
            vm.Selected = A;
            vm.Filter(FilterAction.IncludePid);
            var changed = new List<string?>();
            vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
            Assert.True(await vm.OpenFolderAsync(folder.FullName));
            Assert.Null(vm.Selected);
            Assert.Empty(vm.Bytes);
            Assert.False(vm.CanClear);
            Assert.False(vm.IsLoading);
            Assert.Equal(folder.FullName, vm.DirectoryPath);
            Assert.Equal(1, vm.SkippedCount);
            Assert.Equal(2, Assert.Single(vm.Rows).Record.PayloadSize);
            foreach (string name in new[] { "Rows", "DirectoryPath", "RowSummary", "SkippedCount",
                "IsLoading", "PendingFolder", "PayloadSizeText", "RecordsHint", "PayloadHint" })
                Assert.Contains(name, changed);
        }
        finally { folder.Delete(recursive: true); }
    }

    private static TaskCompletionSource<FolderLoad> Pending() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
