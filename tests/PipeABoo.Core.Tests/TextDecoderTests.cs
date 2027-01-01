using PipeABoo.Core.Analysis;
using Xunit;
using static PipeABoo.Core.Analysis.PayloadEncoding;

namespace PipeABoo.Core.Tests;

public class TextDecoderTests
{
    [Theory]
    [InlineData(Ascii, "", "")]
    [InlineData(Utf8, "", "")]
    [InlineData(Utf16Le, "", "")]
    [InlineData(Ascii, "410042090D0A7F", "A\0B\t\r\n\u007F")]
    [InlineData(Utf8, "4100C3A9E282ACF09F9880", "A\0é€😀")]
    [InlineData(Utf16Le, "48006900", "Hi")]
    [InlineData(Utf16Le, "410000003DD800DE", "A\0😀")]
    [InlineData(Utf16Le, "0041", "\u4100")]
    [InlineData(Utf8, "EFBBBF41", "\uFEFFA")]
    [InlineData(Utf16Le, "FFFE4100", "\uFEFFA")]
    [InlineData(Utf8, "EFBFBD", "\uFFFD")]
    [InlineData(Utf16Le, "FDFF", "\uFFFD")]
    public void ValidInputIsDecodedLiterally(PayloadEncoding encoding, string hex, string expected)
    {
        var result = TextDecoder.Decode(Convert.FromHexString(hex), encoding);
        Assert.Equal(expected, result.Text);
        Assert.Null(result.FirstInvalidByte);
    }

    [Theory]
    [InlineData(Ascii, "418042FF", 1, "A\uFFFDB\uFFFD")]
    [InlineData(Utf8, "C3A9FF42", 2, "é\uFFFDB")]
    [InlineData(Utf8, "41C32842", 1, "A\uFFFD(B")]
    [InlineData(Utf8, "41E282", 1, "A\uFFFD")]
    [InlineData(Utf8, "EFBFBDFF", 3, "\uFFFD\uFFFD")]
    [InlineData(Utf8, "C080", 0, "\uFFFD\uFFFD")]
    [InlineData(Utf16Le, "410042", 2, "A\uFFFD")]
    [InlineData(Utf16Le, "410000D8", 2, "A\uFFFD")]
    [InlineData(Utf16Le, "410000D84200", 2, "A\uFFFDB")]
    [InlineData(Utf16Le, "3DD800DE00D800D8", 4, "😀\uFFFD\uFFFD")]
    [InlineData(Utf16Le, "410000D842", 2, "A\uFFFD\uFFFD")]
    [InlineData(Utf16Le, "00DC4200", 0, "\uFFFDB")]
    public void ReportsFirstInvalidByteAndKeepsValidParts(
        PayloadEncoding encoding, string hex, int offset, string expected)
    {
        byte[] bytes = Convert.FromHexString(hex);
        var result = TextDecoder.Decode(bytes, encoding);
        Assert.Equal(offset, result.FirstInvalidByte);
        Assert.Equal(expected, result.Text);
        Assert.Equal(hex, Convert.ToHexString(bytes));
    }

    [Fact]
    public void WholePayloadPreservesCharactersThatCrossHexRows()
    {
        byte[] utf8 = [.. Enumerable.Repeat((byte)65, 15), 0xE2, 0x82, 0xAC];
        byte[] wide = [.. new byte[14], 0x3D, 0xD8, 0, 0xDE];
        Assert.Equal(new string('A', 15) + "€", TextDecoder.Decode(utf8, Utf8).Text);
        Assert.Equal(new string('\0', 7) + "😀", TextDecoder.Decode(wide, Utf16Le).Text);
    }

    [Fact]
    public void ExplicitEncodingDoesNotChangeWithInputOrByteOrderMark()
    {
        byte[] bytes = [0xFF, 0xFE, 0x48, 0, 0x69, 0];
        Assert.Equal(0, TextDecoder.Decode(bytes, Utf8).FirstInvalidByte);
        Assert.Equal(0, TextDecoder.Decode(bytes, Ascii).FirstInvalidByte);
        Assert.Equal("\uFEFFHi", TextDecoder.Decode(bytes, Utf16Le).Text);
    }
}
