using PipeABoo.Core.Models;
using PipeABoo.Desktop.ViewModels;
using Xunit;

namespace PipeABoo.Desktop.Tests;

public sealed class DifferenceNavigationTests
{
    private static LoadedRecord File(string name, byte[] data) => new(name, new(42, 1, "demo", data));
    private static ComparisonViewModel Pair(byte[] a, byte[] b) =>
        new(File("MAR1.tmp", a), File("MAR2.tmp", b));

    [Theory]
    [InlineData("")]
    [InlineData("00414200")]
    public void IdenticalPayloadsHaveNoCursor(string hex)
    {
        var pair = Pair(Convert.FromHexString(hex), Convert.FromHexString(hex));
        pair.PreviousDifference();
        pair.NextDifference();
        Assert.Null(pair.CurrentOffset);
        Assert.Null(pair.CurrentRowIndex);
        Assert.Equal(0, pair.DifferenceNumber);
        Assert.Empty(pair.NavigationLabel);
        Assert.False(pair.CanPrevious);
        Assert.False(pair.CanNext);
    }

    [Theory]
    [InlineData("00", "FF", 0)]
    [InlineData("4100", "41", 1)]
    [InlineData("", "00", 0)]
    public void SingleDifferenceStartsSelectedAndDoesNotWrap(string a, string b, int offset)
    {
        var pair = Pair(Convert.FromHexString(a), Convert.FromHexString(b));
        Assert.Equal(offset, pair.CurrentOffset);
        Assert.False(pair.CanPrevious);
        Assert.False(pair.CanNext);
        pair.NextDifference();
        pair.PreviousDifference();
        Assert.Equal(offset, pair.CurrentOffset);
        Assert.Equal(1, pair.DifferenceNumber);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BaselineVisitsChangedByteThenBothOneSidedBytesIncludingZero(bool reversed)
    {
        byte[] a = [0x48, 0, 0x69, 0];
        byte[] b = [0x48, 0, 0x6F, 0, 0x21, 0];
        var pair = reversed ? Pair(b, a) : Pair(a, b);
        var rows = pair.Rows;
        var result = pair.Result;
        Assert.Equal("1 of 3  ·  0x00000002", pair.NavigationLabel);
        pair.PreviousDifference();
        CheckWalk(pair, [2, 4, 5]);
        Assert.Same(rows, pair.Rows);
        Assert.Same(result, pair.Result);
        Assert.Equal("48006900", Convert.ToHexString(a));
        Assert.Equal("48006F002100", Convert.ToHexString(b));
    }

    [Fact]
    public void ConsecutiveChangesSpanRowsAndAbutTheTail()
    {
        var b = new byte[20];
        foreach (int i in new[] { 0, 6, 7, 8, 9, 15, 16, 17 }) b[i] = 1;
        var pair = Pair(new byte[18], b);
        CheckWalk(pair, [0, 6, 7, 8, 9, 15, 16, 17, 18, 19]);
    }

    [Fact]
    public void LongEqualGapsLeadToTheExactCellOnEachSide()
    {
        var b = new byte[8193];
        b[513] = 0xFE;
        var pair = Pair(new byte[8192], b);
        Assert.Equal(513, pair.CurrentOffset);
        Assert.Equal(64, pair.CurrentRowIndex);
        pair.NextDifference();
        Assert.Equal(1024, pair.CurrentRowIndex);
        var row = pair.Rows[pair.CurrentRowIndex!.Value];
        Assert.Equal(8192, Assert.Single(row.Left.Cells).Offset);
        Assert.Equal(8192, Assert.Single(row.Right.Cells).Offset);
        Assert.Equal("–", row.Left.Cells[0].Hex);
        Assert.Equal("00", row.Right.Cells[0].Hex);
        pair.PreviousDifference();
        Assert.Equal(513, pair.CurrentOffset);
    }

    [Fact]
    public void MovingNotifiesBindingsAndBlockedMovesAreNoOps()
    {
        var pair = Pair([1, 1], [2, 2]);
        var changes = new List<string?>();
        pair.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        pair.PreviousDifference();
        Assert.Empty(changes);
        pair.NextDifference();
        foreach (var name in new[] { "CurrentOffset", "CurrentRowIndex", "NavigationLabel",
                     "CanPrevious", "CanNext", "DifferenceNumber" })
            Assert.Contains(name, changes);
        changes.Clear();
        pair.NextDifference();
        Assert.Empty(changes);
    }

    [Fact]
    public void OpeningAnotherPairStartsFreshAndBackKeepsInspectorState()
    {
        var a = File("MAR1.tmp", [1, 0, 3]);
        var b = File("MAR2.tmp", [2, 0, 4]);
        var c = File("MAR3.tmp", [1, 5, 3]);
        var vm = new MainViewModel();
        vm.Replace(new FolderLoad("demo", [a, b, c], []));
        vm.SearchText = "DEMO";
        vm.TextMode = PipeABoo.Core.Analysis.PayloadEncoding.Ascii;
        vm.SetSelection([a, b]);
        var text = vm.DisplayText;
        vm.Compare();
        vm.Comparison!.NextDifference();
        Assert.Equal(2, vm.Comparison.CurrentOffset);
        vm.Back();
        Assert.Equal("DEMO", vm.SearchText);
        Assert.Equal(text, vm.DisplayText);
        Assert.Equal(new[] { a, b }, vm.Selection);
        vm.SetSelection([a, c]);
        vm.Compare();
        Assert.Equal(1, vm.Comparison!.CurrentOffset);
        Assert.False(vm.Comparison.CanNext);
        Assert.False(vm.Comparison.CanPrevious);
    }

    private static void CheckWalk(ComparisonViewModel pair, int[] expected)
    {
        Assert.Equal(expected.Length, pair.Result.TotalDifferences);
        void CheckPosition(int i)
        {
            Assert.Equal(i + 1, pair.DifferenceNumber);
            Assert.Equal(expected[i], pair.CurrentOffset);
            Assert.Equal(expected[i] / ComparisonRow.Width, pair.CurrentRowIndex);
            Assert.Equal(i > 0, pair.CanPrevious);
            Assert.Equal(i < expected.Length - 1, pair.CanNext);
        }

        for (int i = 0; i < expected.Length; i++)
        {
            CheckPosition(i);
            pair.NextDifference();
        }
        for (int i = expected.Length - 1; i >= 0; i--)
        {
            CheckPosition(i);
            pair.PreviousDifference();
        }
        CheckPosition(0);
    }
}
