using System.Buffers.Binary;
using System.Text;

namespace PipeABoo.Core.Analysis;

public enum PayloadEncoding { Ascii, Utf8, Utf16Le }

public sealed record DecodedText(string Text, int? FirstInvalidByte);

public static class TextDecoder
{
    private static readonly Encoding Ascii = Encoding.GetEncoding(Encoding.ASCII.CodePage,
        EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly Encoding Utf16Le = new UnicodeEncoding(false, false, true);

    /// <summary>Decode the entire payload using the selected encoding, without BOM detection.</summary>
    public static DecodedText Decode(ReadOnlySpan<byte> payload, PayloadEncoding mode)
    {
        var encoding = mode switch
        {
            PayloadEncoding.Ascii => Ascii,
            PayloadEncoding.Utf8 => Utf8,
            PayloadEncoding.Utf16Le => Utf16Le,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        // A literal U+FFFD is valid text. Only decoder errors should produce a warning.
        try
        {
            return new DecodedText(encoding.GetString(payload), null);
        }
        catch (DecoderFallbackException error)
        {
            var tolerant = Encoding.GetEncoding(encoding.CodePage, EncoderFallback.ExceptionFallback,
                new DecoderReplacementFallback("\uFFFD"));
            int offset = mode == PayloadEncoding.Utf16Le ? InvalidUtf16Offset(payload) : error.Index;
            return new DecodedText(tolerant.GetString(payload), offset);
        }
    }

    // UnicodeEncoding can report the character after an unpaired high surrogate.
    // Walk complete code units only on the malformed UTF-16LE path.
    private static int InvalidUtf16Offset(ReadOnlySpan<byte> bytes)
    {
        int offset = 0;
        while (bytes.Length - offset >= 2)
        {
            char current = (char)BinaryPrimitives.ReadUInt16LittleEndian(bytes[offset..]);
            if (char.IsSurrogate(current))
            {
                if (bytes.Length - offset < 4 ||
                    !char.IsSurrogatePair(current, (char)BinaryPrimitives.ReadUInt16LittleEndian(bytes[(offset + 2)..])))
                    break;
                offset += 2;
            }
            offset += 2;
        }
        return offset;
    }
}
