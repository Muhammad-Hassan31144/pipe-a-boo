using PipeABoo.Core.Models;
using PipeABoo.Desktop.ViewModels;
using Xunit;

namespace PipeABoo.Desktop.Tests;

public class InspectorTests
{
    private static readonly LoadedRecord A = new("MAR1.tmp", new(42, 10, "demo", [0x48, 0, 0x69, 0]));
    private static readonly LoadedRecord B = new("MAR2.tmp", new(42, 11, "other", [0x42]));
    private static readonly LoadedRecord C = new("MAR3.tmp", new(43, 12, "demo", []));
    private static FolderLoad Load(params LoadedRecord[] rows) => new("pair", rows, []);

    [Theory]
    [InlineData(FilterAction.IncludePid, "MAR1.tmp,MAR2.tmp")]
    [InlineData(FilterAction.ExcludePid, "MAR3.tmp")]
    [InlineData(FilterAction.IncludePipe, "MAR1.tmp,MAR3.tmp")]
    [InlineData(FilterAction.ExcludePipe, "MAR2.tmp")]
    public void FiltersFollowTheSelectedRowAndClearRestoresOrder(FilterAction action, string names)
    {
        var vm = new MainViewModel();
        vm.Replace(Load(A, B, C));
        vm.Selected = A;
        vm.Filter(action);
        Assert.Equal(names, string.Join(",", vm.Rows.Select(row => row.SourceFile)));
        Assert.True(vm.CanClear);
        vm.ClearFilters();
        Assert.Equal(new[] { A, B, C }, vm.Rows);
        Assert.False(vm.CanClear);
    }

    [Fact]
    public void FiltersStackAndExcludingTheSelectionClearsThePayload()
    {
        var vm = new MainViewModel();
        vm.Replace(Load(A, B, C));
        vm.Selected = A;
        vm.Filter(FilterAction.IncludePid);
        Assert.Same(A, vm.Selected);
        vm.Filter(FilterAction.ExcludePipe);
        Assert.Same(B, Assert.Single(vm.Rows));
        Assert.Null(vm.Selected);
        Assert.Empty(vm.Bytes);
        Assert.False(vm.CanFilter);
    }

    [Fact]
    public void EmptyResultsCanBeClearedWithoutASelection()
    {
        var vm = new MainViewModel();
        vm.Replace(Load(A, C));
        vm.Selected = A;
        vm.Filter(FilterAction.ExcludePipe);
        Assert.Empty(vm.Rows);
        Assert.True(vm.CanClear);
        vm.ClearFilters();
        Assert.Equal(2, vm.Rows.Count);
    }

    [Fact]
    public void ReplacingTheLoadDropsTheOldSelectionAndFilters()
    {
        var vm = new MainViewModel();
        vm.Replace(Load(A, B));
        vm.Selected = A;
        vm.Filter(FilterAction.IncludePipe);
        vm.Replace(new FolderLoad("different", [C], [new("MARbad.tmp", "Broken header")]));
        Assert.Same(C, Assert.Single(vm.Rows));
        Assert.Equal("different", vm.DirectoryPath);
        Assert.Null(vm.Selected);
        Assert.False(vm.CanClear);
        Assert.Empty(vm.Bytes);
        Assert.Equal("MARbad.tmp", Assert.Single(vm.Issues).SourceFile);
    }

    [Fact]
    public void SelectionShowsOnlyPayloadAndEmptyPayloadClearsIt()
    {
        var vm = new MainViewModel();
        vm.Replace(Load(A, C));
        vm.Selected = A;
        Assert.Equal(new HexRow("00000000", "48 00 69 00", "H.i."), Assert.Single(vm.Bytes));
        vm.Selected = C;
        Assert.Empty(vm.Bytes);
        Assert.True(vm.CanFilter);
    }

    [Fact]
    public void SixteenByteRowsKeepOffsetsAndRenderNonPrintableBytesAsDots()
    {
        byte[] data = [0, 0x1F, 0x20, 0x7E, 0x7F, 0x80, 0xFF, 0x41, 0x42, 0x43, 0x44,
            0x45, 0x46, 0x47, 0x48, 0x49, 0x4A, 0];
        var original = data.ToArray();
        var rows = HexRow.Format(data);
        Assert.Equal(2, rows.Count);
        Assert.Equal("00 1F 20 7E 7F 80 FF 41 42 43 44 45 46 47 48 49", rows[0].Hex);
        Assert.Equal(".. ~...ABCDEFGHI", rows[0].Ascii);
        Assert.Equal(new HexRow("00000010", "4A 00", "J."), rows[1]);
        Assert.Equal(original, data);
    }

    [Fact]
    public async Task FailedOpenKeepsTheCurrentViewAndSelection()
    {
        var vm = new MainViewModel();
        vm.Replace(Load(A, C));
        vm.Selected = A;
        vm.Filter(FilterAction.IncludePid);
        string missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => vm.OpenFolderAsync(missing));
        Assert.False(vm.IsLoading);
        Assert.Same(A, vm.Selected);
        Assert.Same(A, Assert.Single(vm.Rows));
        Assert.True(vm.CanClear);
        Assert.Single(vm.Bytes);
    }
}
