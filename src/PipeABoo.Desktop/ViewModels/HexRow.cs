namespace PipeABoo.Desktop.ViewModels;

public sealed record HexRow(string Offset, string Hex, string Ascii)
{
    public static IReadOnlyList<HexRow> Format(byte[] payload)
    {
        const int width = 16;
        var rows = new List<HexRow>();
        Span<char> ascii = stackalloc char[width];
        for (int offset = 0; offset < payload.Length;)
        {
            int count = Math.Min(width, payload.Length - offset);
            for (int i = 0; i < count; i++)
            {
                byte b = payload[offset + i];
                ascii[i] = b is >= 0x20 and <= 0x7E ? (char)b : '.';
            }
            string hex = BitConverter.ToString(payload, offset, count).Replace('-', ' ');
            rows.Add(new HexRow(offset.ToString("X8"), hex, new string(ascii[..count])));
            offset += count;
        }
        return rows;
    }
}
