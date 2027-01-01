using PipeABoo.Core.Models;
using PipeABoo.Desktop.ViewModels;
using Xunit;
using static PipeABoo.Core.Analysis.PayloadEncoding;

namespace PipeABoo.Desktop.Tests;

public class TextViewTests
{
    private static readonly LoadedRecord Wide = new("MAR1.tmp", new(42, 1, "demo", [0x48, 0, 0x69, 0]));
    private static readonly LoadedRecord Accent = new("MAR2.tmp", new(42, 2, "demo", [0xC3, 0xA9]));
    private static readonly LoadedRecord Broken = new("MAR3.tmp", new(43, 3, "bad", [0x41, 0xFF, 0x42]));
    private static readonly LoadedRecord Empty = new("MAR4.tmp", new(43, 4, "empty", []));

    private static MainViewModel Open()
    {
        var vm = new MainViewModel();
        vm.Replace(new FolderLoad("sample", [Wide, Accent, Broken, Empty], []));
        return vm;
    }

    [Fact]
    public void SwitchingViewsKeepsTheOriginalBytesAndHexRows()
    {
        var vm = Open();
        vm.Selected = Wide;
        var rows = vm.Bytes;
        Assert.Empty(vm.DisplayText);
        vm.TextMode = Ascii;
        Assert.Equal("H␀i␀", vm.DisplayText);
        vm.TextMode = Utf8;
        Assert.Equal("H␀i␀", vm.DisplayText);
        vm.TextMode = Utf16Le;
        Assert.Equal("Hi", vm.DisplayText);
        Assert.Empty(vm.TextWarning);
        vm.TextMode = null;
        Assert.Empty(vm.DisplayText);
        Assert.Same(rows, vm.Bytes);
        Assert.Equal("48 00 69 00", Assert.Single(vm.Bytes).Hex);
        Assert.Equal("48006900", Convert.ToHexString(Wide.Record.Payload));
        Assert.Equal("4 bytes", vm.PayloadSizeText);
    }

    [Fact]
    public void WarningsTrackTheCurrentEncodingAndSelectionOnly()
    {
        var vm = Open();
        vm.TextMode = Utf8;
        vm.Selected = Broken;
        Assert.Equal("A\uFFFDB", vm.DisplayText);
        Assert.Contains("UTF-8", vm.TextWarning);
        Assert.Contains("0x00000001", vm.TextWarning);
        vm.TextMode = Utf16Le;
        Assert.Contains("UTF-16LE", vm.TextWarning);
        Assert.Contains("0x00000002", vm.TextWarning);
        vm.Selected = Accent;
        vm.TextMode = Ascii;
        Assert.Contains("ASCII", vm.TextWarning);
        vm.TextMode = Utf8;
        Assert.Equal("é", vm.DisplayText);
        Assert.Empty(vm.TextWarning);
        Assert.Equal(0, vm.SkippedCount);
    }

    [Fact]
    public void EmptyAndHiddenSelectionsAndFolderChangesClearStaleText()
    {
        var vm = Open();
        vm.TextMode = Utf8;
        Assert.Empty(vm.DisplayText);
        vm.Selected = Broken;
        vm.Selected = Empty;
        Assert.Empty(vm.TextWarning);
        Assert.Empty(vm.DisplayText);
        Assert.Contains("empty", vm.PayloadHint);
        vm.Selected = Broken;
        vm.SearchText = "demo";
        Assert.Empty(vm.DisplayText);
        Assert.Empty(vm.TextWarning);
        Assert.Contains("Select", vm.PayloadHint);
        vm.Selected = Accent;
        Assert.Equal("é", vm.DisplayText);
        vm.Replace(new FolderLoad("new", [Wide], []));
        Assert.Empty(vm.DisplayText);
        Assert.Empty(vm.TextWarning);
    }

    [Fact]
    public void ComparisonStillUsesRawPayloadsAndBackPreservesTheTextView()
    {
        var vm = Open();
        vm.SearchText = "demo";
        vm.TextMode = Utf16Le;
        vm.SetSelection([Wide, Accent]);
        Assert.Equal("Hi", vm.DisplayText);
        vm.Compare();
        Assert.Equal(2, vm.Comparison!.Result.ChangedCount);
        Assert.Equal(2, vm.Comparison.Result.OnlyLeftCount);
        vm.Back();
        Assert.Equal(Utf16Le, vm.TextMode);
        Assert.Equal("Hi", vm.DisplayText);
        Assert.Equal("demo", vm.SearchText);
        Assert.True(vm.CanCompare);
    }

    [Fact]
    public void DecoderRunsOnlyForTextViewsAndNotifiesBothBindings()
    {
        var vm = Open();
        vm.Selected = Broken;
        Assert.Empty(vm.TextWarning);
        var changes = new List<string?>();
        vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        vm.TextMode = Utf8;
        Assert.Contains(nameof(vm.DisplayText), changes);
        Assert.Contains(nameof(vm.TextWarning), changes);
        Assert.NotEmpty(vm.TextWarning);
        vm.TextMode = null;
        Assert.Empty(vm.TextWarning);
        Assert.Empty(vm.DisplayText);
    }
}
