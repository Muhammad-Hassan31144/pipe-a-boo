using System.Buffers.Binary;
using System.Text;
using PipeABoo.Core.Models;

namespace PipeABoo.Core.Parsing;

public static class CaptureReader
{
    private const int MaxNameBytes = 1024; // Includes the UTF-16LE terminator.

    /// <summary>Reads one recording from the current position to EOF and leaves input open.</summary>
    public static PipeRecord Read(Stream input)
    {
        Span<byte> header = stackalloc byte[12];
        input.ReadExactly(header);
        uint processId = BinaryPrimitives.ReadUInt32LittleEndian(header);
        ulong counter = BinaryPrimitives.ReadUInt64LittleEndian(header[4..]);
        string pipeName = ReadPipeName(input);

        using var payload = new MemoryStream();
        input.CopyTo(payload);
        return new PipeRecord(processId, counter, pipeName, payload.ToArray());
    }

    private static string ReadPipeName(Stream input)
    {
        Span<byte> name = stackalloc byte[MaxNameBytes];
        // Two adjacent zero bytes can straddle characters. Check only aligned pairs.
        for (int offset = 0; offset < name.Length; offset += 2)
        {
            Span<byte> pair = name.Slice(offset, 2);
            input.ReadExactly(pair);
            if (pair[0] == 0 && pair[1] == 0)
                return Encoding.Unicode.GetString(name[..offset]);
        }

        throw new InvalidDataException("Pipe name exceeds the recording format's scan limit.");
    }
}
