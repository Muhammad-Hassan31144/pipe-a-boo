using PipeABoo.Core.Models;
using PipeABoo.Desktop.ViewModels;
using Xunit;
using static PipeABoo.Core.Models.DifferenceKind;

namespace PipeABoo.Desktop.Tests;

public class ComparisonTests
{
    private static readonly LoadedRecord A = new("MAR0001.tmp", new(42, 1000, "demo", [0x48, 0, 0x69, 0]));
    private static readonly LoadedRecord B = new("MAR0002.tmp", new(43, 2000, "demo", [0x48, 0, 0x6F, 0, 0x21, 0]));
    private static readonly LoadedRecord C = new("MAR0003.tmp", new(42, 1000, "other", []));
    private static FolderLoad Load => new("pair", [A, B, C], [new("bad.tmp", "Bad header")]);

    [Fact]
    public void OnlyTwoDistinctCurrentRowsEnableCompare()
    {
        var vm = new MainViewModel();
        vm.Replace(Load);
        foreach (LoadedRecord[] rows in new LoadedRecord[][] { [], [A], [A, A], [A, B, C], [A, B with { }] })
        {
            vm.SetSelection(rows);
            Assert.False(vm.CanCompare);
            vm.Compare();
            Assert.Null(vm.Comparison);
        }
        vm.SetSelection([C, A]); // Same PID and counter, different files.
        Assert.True(vm.CanCompare);
        vm.Compare();
        Assert.Same(C, vm.Comparison!.Left);
        Assert.Same(A, vm.Comparison.Right);
    }

    [Fact]
    public void BackRetainsSelectionOrderFiltersAndInspectorData()
    {
        var vm = new MainViewModel();
        vm.Replace(Load);
        vm.Selected = A;
        vm.Filter(FilterAction.IncludePipe);
        vm.SetSelection([B, A]);
        var rows = vm.Rows;
        var bytes = vm.Bytes;
        vm.Compare();
        Assert.True(vm.IsComparing);
        Assert.Same(B, vm.Comparison!.Left);
        Assert.Same(A, vm.Comparison.Right);
        vm.Back();
        Assert.False(vm.IsComparing);
        Assert.Null(vm.Comparison);
        Assert.Same(rows, vm.Rows);
        Assert.Same(bytes, vm.Bytes);
        Assert.Same(B, vm.Selected);
        Assert.Equal(new[] { B, A }, vm.Selection);
        Assert.True(vm.CanCompare);
        Assert.True(vm.CanClear);
        Assert.Equal("2 of 3 records", vm.RowSummary);
        Assert.Equal(1, vm.SkippedCount);
    }

    [Fact]
    public void FiltersKeepOnlyVisibleSelectionsAndClearingDoesNotReviveHiddenRows()
    {
        var vm = new MainViewModel();
        vm.Replace(Load);
        vm.SetSelection([A, B]);
        vm.Filter(FilterAction.IncludePipe);
        Assert.True(vm.CanCompare);
        vm.Filter(FilterAction.ExcludePid);
        Assert.Same(B, Assert.Single(vm.Selection));
        Assert.Same(B, vm.Selected);
        Assert.False(vm.CanCompare);
        vm.SetSelection([B, A]);
        vm.ClearFilters();
        Assert.Same(B, Assert.Single(vm.Selection));
        Assert.False(vm.CanCompare);
    }

    [Fact]
    public void SuccessfulReloadInvalidatesEvenTheSameFileNames()
    {
        var vm = new MainViewModel();
        vm.Replace(Load);
        vm.SetSelection([A, B]);
        vm.Compare();
        vm.Replace(new FolderLoad("new", [A with { }, B with { }], []));
        Assert.False(vm.IsComparing);
        Assert.Null(vm.Comparison);
        Assert.Empty(vm.Selection);
        Assert.Empty(vm.Bytes);
        vm.SetSelection([A, B]);
        Assert.False(vm.CanCompare);
    }

    [Fact]
    public async Task CancelledOrFailedLoadKeepsTheActiveComparison()
    {
        var waiting = new TaskCompletionSource<FolderLoad>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new MainViewModel((path, token) => path == "bad"
            ? Task.FromException<FolderLoad>(new IOException()) : waiting.Task.WaitAsync(token));
        vm.Replace(Load);
        vm.SetSelection([A, B]);
        vm.Compare();
        var original = vm.Comparison;
        var open = vm.OpenFolderAsync("slow");
        vm.CancelLoad();
        Assert.False(await open);
        Assert.Same(original, vm.Comparison);
        await Assert.ThrowsAsync<IOException>(() => vm.OpenFolderAsync("bad"));
        Assert.Same(original, vm.Comparison);
        Assert.True(vm.IsComparing);
    }

    [Fact]
    public void BaselinePairHasAnActualZeroOppositeAMissingByte()
    {
        var pair = new ComparisonViewModel(A, B);
        Assert.Equal("3 differences", pair.Summary);
        Assert.Equal((3, 1, 0, 2), (pair.Result.SameCount, pair.Result.ChangedCount,
            pair.Result.OnlyLeftCount, pair.Result.OnlyRightCount));
        var row = Assert.Single(pair.Rows);
        Assert.Equal("00000000", row.Offset);
        Assert.Equal(new[] { "48", "00", "69", "00", "–", "–" }, row.Left.Cells.Select(c => c.Hex));
        Assert.Equal(new[] { "48", "00", "6F", "00", "21", "00" }, row.Right.Cells.Select(c => c.Hex));
        Assert.Equal("H.i.––", row.Left.Ascii);
        Assert.Equal("H.o.!.", row.Right.Ascii);
        Assert.Null(row.Left.Cells[1].Kind);
        Assert.Equal(Changed, row.Left.Cells[2].Kind);
        Assert.Equal(Changed, row.Right.Cells[2].Kind);
        Assert.True(row.Left.Cells[5].IsMissing);
        Assert.False(row.Right.Cells[5].IsMissing);
        Assert.Equal(OnlyRight, row.Right.Cells[5].Kind);
        Assert.Contains("0x00000005", row.Right.Cells[5].Description);
    }

    [Fact]
    public void ReversingThePairPutsTheMissingBytesOnTheRight()
    {
        var row = Assert.Single(new ComparisonViewModel(B, A).Rows);
        Assert.Equal(OnlyLeft, row.Left.Cells[5].Kind);
        Assert.Equal("00", row.Left.Cells[5].Hex);
        Assert.Equal("–", row.Right.Cells[5].Hex);
        Assert.True(row.Right.Cells[5].IsMissing);
    }

    [Fact]
    public void ChangesAcrossRowsAndPartialTailsStayAligned()
    {
        byte[] a = new byte[17];
        byte[] b = new byte[16];
        a[7] = a[8] = a[10] = a[15] = 0xFF;
        var pair = new ComparisonViewModel(A with { Record = A.Record with { Payload = a } },
            B with { Record = B.Record with { Payload = b } });
        Assert.Equal(new[] { "00000000", "00000008", "00000010" }, pair.Rows.Select(r => r.Offset));
        Assert.Equal(Changed, pair.Rows[0].Left.Cells[7].Kind);
        Assert.Equal(Changed, pair.Rows[1].Right.Cells[0].Kind);
        Assert.Null(pair.Rows[1].Left.Cells[1].Kind);
        Assert.Equal(Changed, pair.Rows[1].Right.Cells[2].Kind);
        Assert.Equal(Changed, pair.Rows[1].Right.Cells[7].Kind);
        Assert.Equal("00", Assert.Single(pair.Rows[2].Left.Cells).Hex);
        Assert.Equal("–", Assert.Single(pair.Rows[2].Right.Cells).Hex);
    }

    [Fact]
    public void IdenticalAndEmptyPayloadsAreExplicit()
    {
        var same = new ComparisonViewModel(A, B with { Record = A.Record });
        Assert.Equal("Identical payloads", same.Summary);
        Assert.All(Assert.Single(same.Rows).Left.Cells, c => Assert.Null(c.Kind));
        var empty = new ComparisonViewModel(C, B with { Record = C.Record });
        Assert.Empty(empty.Rows);
        Assert.Equal("Both payloads are empty.", empty.EmptyHint);
        Assert.Equal("Identical payloads", empty.Summary);
        var one = new ComparisonViewModel(C, B with { Record = B.Record with { Payload = [0] } });
        Assert.Equal("1 difference", one.Summary);
        Assert.Equal("–", Assert.Single(one.Rows).Left.Ascii);
        Assert.Empty(one.EmptyHint);
    }

    [Fact]
    public void BindingsAreNotifiedOnSelectionCompareAndBack()
    {
        var vm = new MainViewModel();
        vm.Replace(Load);
        var names = new List<string?>();
        vm.PropertyChanged += (_, e) => names.Add(e.PropertyName);
        vm.SetSelection([A, B]);
        Assert.Contains(nameof(vm.CanCompare), names);
        Assert.Contains(nameof(vm.SelectionHint), names);
        foreach (Action action in new Action[] { vm.Compare, vm.Back })
        {
            names.Clear();
            action();
            Assert.Contains(nameof(vm.Comparison), names);
            Assert.Contains(nameof(vm.IsComparing), names);
        }
    }
}
