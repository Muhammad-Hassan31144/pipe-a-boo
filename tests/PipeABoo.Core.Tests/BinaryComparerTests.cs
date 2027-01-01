using PipeABoo.Core.Analysis;
using PipeABoo.Core.Models;
using PipeABoo.Core.Parsing;
using Xunit;
using static PipeABoo.Core.Models.DifferenceKind;

namespace PipeABoo.Core.Tests;

public sealed class BinaryComparerTests
{
    [Theory]
    [InlineData("", "", 0, 0, 0, 0)]
    [InlineData("00FF00", "00FF00", 3, 0, 0, 0)]
    [InlineData("00", "", 0, 0, 1, 0)]
    [InlineData("", "FF00", 0, 0, 0, 2)]
    [InlineData("4100", "41", 1, 0, 1, 0)]
    [InlineData("41", "4100", 1, 0, 0, 1)]
    [InlineData("AB00", "ABFF", 1, 1, 0, 0)]
    [InlineData("010203", "040506", 0, 3, 0, 0)]
    public void CountsMissingAndChangedBytesSeparately(
        string a, string b, int same, int changed, int onlyLeft, int onlyRight)
    {
        var result = BinaryComparer.Compare(Convert.FromHexString(a), Convert.FromHexString(b));

        Assert.Equal(same, result.SameCount);
        Assert.Equal(changed, result.ChangedCount);
        Assert.Equal(onlyLeft, result.OnlyLeftCount);
        Assert.Equal(onlyRight, result.OnlyRightCount);
        Assert.Equal(changed + onlyLeft + onlyRight, result.TotalDifferences);
        Assert.Equal(result.TotalDifferences, result.Ranges.Sum(range => range.Length));
        Assert.Equal(a == b, result.IsIdentical);
        if (a == b) Assert.Empty(result.Ranges);
    }

    [Fact]
    public void BaselineOffsetsAreRelativeToThePayload()
    {
        // Independent synthetic recordings, including distinct headers and a final zero.
        using var a = new MemoryStream(Convert.FromHexString(
            "2A000000E803000000000000640065006D006F00000048006900"));
        using var b = new MemoryStream(Convert.FromHexString(
            "2B000000D007000000000000640065006D006F00000048006F002100"));

        var result = BinaryComparer.Compare(CaptureReader.Read(a).Payload, CaptureReader.Read(b).Payload);

        Assert.Equal(3, result.SameCount);
        Assert.Equal(1, result.ChangedCount);
        Assert.Equal(0, result.OnlyLeftCount);
        Assert.Equal(2, result.OnlyRightCount);
        Assert.Equal(3, result.TotalDifferences);
        Assert.Equal(new[] { new DifferenceRange(2, 1, Changed), new DifferenceRange(4, 2, OnlyRight) },
            result.Ranges);
    }

    [Fact]
    public void ReversingInputsKeepsOffsetsAndSwapsTheOneSidedRange()
    {
        byte[] a = [0xFF, 0x11, 0x80, 0];
        byte[] b = [0, 0x11, 0x81];
        var forward = BinaryComparer.Compare(a, b);
        var reverse = BinaryComparer.Compare(b, a);

        Assert.Equal(new[] { new DifferenceRange(0, 1, Changed), new DifferenceRange(2, 1, Changed),
            new DifferenceRange(3, 1, OnlyLeft) }, forward.Ranges);
        Assert.Equal(new[] { new DifferenceRange(0, 1, Changed), new DifferenceRange(2, 1, Changed),
            new DifferenceRange(3, 1, OnlyRight) }, reverse.Ranges);
        Assert.Equal(new byte[] { 0xFF, 0x11, 0x80, 0 }, a);
        Assert.Equal(new byte[] { 0, 0x11, 0x81 }, b);
    }

    [Fact]
    public void AnInsertionDoesNotRealignLaterBytes()
    {
        var result = BinaryComparer.Compare([1, 2, 3], [1, 0, 2, 3]);

        Assert.Equal(new[] { new DifferenceRange(1, 2, Changed), new DifferenceRange(3, 1, OnlyRight) },
            result.Ranges);
    }

    [Fact]
    public void AdjacentChangesStayTogetherAcrossTheHexRowBoundary()
    {
        byte[] a = new byte[18];
        byte[] b = new byte[18];
        b[15] = b[16] = 0xFF;

        var result = BinaryComparer.Compare(a, b);

        Assert.Equal(new DifferenceRange(15, 2, Changed), Assert.Single(result.Ranges));
    }

    [Fact]
    public void ALongZeroTailIsOneRange()
    {
        var result = BinaryComparer.Compare([], new byte[1_000_000]);
        Assert.Equal(1_000_000, result.TotalDifferences);
        Assert.Equal(new DifferenceRange(0, 1_000_000, OnlyRight), Assert.Single(result.Ranges));
    }
}
