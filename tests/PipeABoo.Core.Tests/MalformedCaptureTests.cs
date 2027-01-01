using System.Text;
using PipeABoo.Core.Parsing;
using Xunit;

namespace PipeABoo.Core.Tests;

public class MalformedCaptureTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(11)]
    public void RejectsIncompleteHeader(int length)
    {
        using var input = new MemoryStream(new byte[length], writable: false);

        AssertRejected(input, "Incomplete 12-byte recording header.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("41004200")]
    public void RejectsNameWithoutTerminator(string hex)
    {
        using var input = WithHeader(Convert.FromHexString(hex));

        AssertRejected(input, "Missing pipe name terminator.");
    }

    [Theory]
    [InlineData("41")]
    [InlineData("410000")] // Last two zeros straddle a code unit boundary.
    public void DistinguishesAnOddFinalByteFromAMissingTerminator(string hex)
    {
        using var input = WithHeader(Convert.FromHexString(hex));

        AssertRejected(input, "Incomplete UTF-16LE code unit in pipe name.");
    }

    [Theory]
    [InlineData("00D8")]     // High surrogate alone.
    [InlineData("00DC")]     // Low surrogate alone.
    [InlineData("00D84100")] // High surrogate followed by a normal character.
    public void RejectsUnpairedSurrogatesBeforeReadingPayload(string hex)
    {
        byte[] name = Convert.FromHexString(hex);
        using var input = WithHeader([.. name, 0, 0, 0xFF, 0x80]);

        AssertRejected(input, "Invalid UTF-16LE pipe name.");
        Assert.Equal(12 + name.Length + 2, input.Position);
    }

    [Fact]
    public void AcceptsTerminatorInLastAllowedPairAndPreservesArbitraryPayload()
    {
        // 509 single units plus a surrogate pair leave exactly two bytes for the terminator.
        string name = new string('A', 509) + "\U0001F47B";
        byte[] payload = [0x00, 0xD8, 0xFF];
        using var input = WithHeader([.. Encoding.Unicode.GetBytes(name), 0, 0, .. payload]);

        var record = CaptureReader.Read(input);

        Assert.Equal(name, record.PipeName);
        Assert.Equal(payload, record.Payload);
    }

    [Fact]
    public void RejectsTerminatorOutsideLimitWithoutReadingPastLimit()
    {
        byte[] name = Encoding.Unicode.GetBytes(new string('B', 512));
        using var input = WithHeader([.. name, 0, 0, 0xFF]);

        AssertRejected(input, "No pipe name terminator within 1024 bytes.");
        Assert.Equal(12 + 1024, input.Position);
    }

    private static MemoryStream WithHeader(byte[] body) =>
        new([.. new byte[12], .. body], writable: false);

    private static void AssertRejected(Stream input, string reason)
    {
        var error = Assert.Throws<InvalidDataException>(() => CaptureReader.Read(input));
        Assert.Equal(reason, error.Message);
        Assert.True(input.CanRead);
    }
}
