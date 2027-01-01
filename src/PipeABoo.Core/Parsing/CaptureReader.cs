using System.Buffers.Binary;
using System.Text;
using PipeABoo.Core.Models;

namespace PipeABoo.Core.Parsing;

public static class CaptureReader
{
    private const int MaxNameBytes = 1024; // Includes the UTF-16LE terminator.
    private static readonly UnicodeEncoding StrictUtf16Le =
        new(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);

    /// <summary>Reads one recording from the current position to EOF and leaves input open.</summary>
    /// <exception cref="InvalidDataException">The header or pipe name is malformed.</exception>
    public static PipeRecord Read(Stream input)
    {
        Span<byte> header = stackalloc byte[12];
        if (input.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length)
            throw new InvalidDataException("Incomplete 12-byte recording header.");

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
            int count = input.ReadAtLeast(pair, pair.Length, throwOnEndOfStream: false);
            if (count == 0)
                throw new InvalidDataException("Missing pipe name terminator.");
            if (count == 1)
                throw new InvalidDataException("Incomplete UTF-16LE code unit in pipe name.");
            if (pair[0] != 0 || pair[1] != 0)
                continue;

            try
            {
                return StrictUtf16Le.GetString(name[..offset]);
            }
            catch (DecoderFallbackException error)
            {
                throw new InvalidDataException("Invalid UTF-16LE pipe name.", error);
            }
        }

        throw new InvalidDataException($"No pipe name terminator within {MaxNameBytes} bytes.");
    }
}
