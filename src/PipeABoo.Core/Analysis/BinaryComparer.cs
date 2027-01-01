using PipeABoo.Core.Models;

namespace PipeABoo.Core.Analysis;

public static class BinaryComparer
{
    /// <summary>
    /// Compares raw payload bytes at matching offsets without padding or realignment.
    /// The result retains no references to the inputs.
    /// </summary>
    public static DiffResult Compare(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        int shared = Math.Min(left.Length, right.Length);
        var ranges = new List<DifferenceRange>();
        int changed = 0;
        int offset = 0;
        while (offset < shared)
        {
            if (left[offset] == right[offset])
            {
                offset++;
                continue;
            }

            int start = offset;
            do
            {
                offset++;
            } while (offset < shared && left[offset] != right[offset]);

            int length = offset - start;
            ranges.Add(new DifferenceRange(start, length, DifferenceKind.Changed));
            changed += length;
        }

        // A trailing zero still exists. The shorter side has no byte at that offset.
        if (left.Length != right.Length)
        {
            var side = left.Length > right.Length ? DifferenceKind.OnlyLeft : DifferenceKind.OnlyRight;
            ranges.Add(new DifferenceRange(shared, Math.Abs(left.Length - right.Length), side));
        }

        return new DiffResult(left.Length, right.Length, changed, ranges);
    }
}
