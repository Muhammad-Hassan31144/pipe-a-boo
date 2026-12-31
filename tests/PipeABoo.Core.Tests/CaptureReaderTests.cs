using PipeABoo.Core.Parsing;
using Xunit;

namespace PipeABoo.Core.Tests;

public class CaptureReaderTests
{
    [Fact]
    public void FirstExampleCountsOnlyTheFourPayloadBytes()
    {
        byte[] recording =
        [
            0x2A, 0, 0, 0,
            0xE8, 0x03, 0, 0, 0, 0, 0, 0,
            0x64, 0, 0x65, 0, 0x6D, 0, 0x6F, 0, 0, 0,
            0x48, 0, 0x69, 0
        ];
        using var input = new MemoryStream(recording, writable: false);

        var record = CaptureReader.Read(input);

        Assert.Equal(42u, record.ProcessId);
        Assert.Equal(1000ul, record.PerformanceCounter);
        Assert.Equal("demo", record.PipeName);
        Assert.Equal(4, record.PayloadSize);
        Assert.Equal(new byte[] { 0x48, 0, 0x69, 0 }, record.Payload);
    }

    [Fact]
    public void SecondExampleKeepsTheFinalZeroByte()
    {
        byte[] recording =
        [
            0x2B, 0, 0, 0,
            0xD0, 0x07, 0, 0, 0, 0, 0, 0,
            0x64, 0, 0x65, 0, 0x6D, 0, 0x6F, 0, 0, 0,
            0x48, 0, 0x6F, 0, 0x21, 0
        ];
        using var input = new MemoryStream(recording, writable: false);

        var record = CaptureReader.Read(input);

        Assert.Equal(43u, record.ProcessId);
        Assert.Equal(2000ul, record.PerformanceCounter);
        Assert.Equal("demo", record.PipeName);
        Assert.Equal(6, record.PayloadSize);
        Assert.Equal(new byte[] { 0x48, 0, 0x6F, 0, 0x21, 0 }, record.Payload);
    }

    [Fact]
    public void UnicodeNameEndsOnlyAtAnAlignedNullCodeUnit()
    {
        byte[] recording =
        [
            0x78, 0x56, 0x34, 0xF2,
            0xEF, 0xCD, 0xAB, 0x89, 0x67, 0x45, 0x23, 0xF1,
            // The adjacent zeros between A and Ā straddle two code units.
            0x41, 0, 0, 0x01, 0x3D, 0xD8, 0x7B, 0xDC, 0, 0,
            0, 0, 0xFF, 0, 0x80
        ];
        using var input = new MemoryStream(recording, writable: false);

        var record = CaptureReader.Read(input);

        Assert.Equal(0xF2345678u, record.ProcessId);
        Assert.Equal(0xF123456789ABCDEFul, record.PerformanceCounter);
        Assert.Equal("AĀ\U0001F47B", record.PipeName);
        Assert.Equal(new byte[] { 0, 0, 0xFF, 0, 0x80 }, record.Payload);
    }

    [Fact]
    public void EmptyPayloadIsValid()
    {
        byte[] recording = [1, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0x58, 0, 0, 0];
        using var input = new MemoryStream(recording, writable: false);

        var record = CaptureReader.Read(input);

        Assert.Equal("X", record.PipeName);
        Assert.Empty(record.Payload);
        Assert.Equal(0, record.PayloadSize);
    }

    [Fact]
    public void ReadsFromCurrentPositionAndLeavesCallerStreamOpenAtEnd()
    {
        byte[] prefixed = [0xFF, 7, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0x59, 0, 0, 0, 0xAB];
        using var input = new MemoryStream(prefixed, writable: false) { Position = 1 };

        var record = CaptureReader.Read(input);

        Assert.Equal(7u, record.ProcessId);
        Assert.Equal("Y", record.PipeName);
        Assert.Equal(new byte[] { 0xAB }, record.Payload);
        Assert.True(input.CanRead);
        Assert.Equal(input.Length, input.Position);
    }
}
