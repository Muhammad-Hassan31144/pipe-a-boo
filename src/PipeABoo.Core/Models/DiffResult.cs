namespace PipeABoo.Core.Models;

public enum DifferenceKind { Changed, OnlyLeft, OnlyRight }

/// <summary>A run of differences beginning at a zero-based payload offset.</summary>
public readonly record struct DifferenceRange(int Offset, int Length, DifferenceKind Kind);

/// <summary>Counts are in bytes. Ranges are ordered, non-overlapping and omit equal bytes.</summary>
public sealed class DiffResult
{
    internal DiffResult(int leftLength, int rightLength, int changed, List<DifferenceRange> ranges)
    {
        SameCount = Math.Min(leftLength, rightLength) - changed;
        ChangedCount = changed;
        OnlyLeftCount = Math.Max(0, leftLength - rightLength);
        OnlyRightCount = Math.Max(0, rightLength - leftLength);
        Ranges = ranges.AsReadOnly();
    }

    public int SameCount { get; }
    public int ChangedCount { get; }
    public int OnlyLeftCount { get; }
    public int OnlyRightCount { get; }
    public int TotalDifferences => ChangedCount + OnlyLeftCount + OnlyRightCount;
    public bool IsIdentical => TotalDifferences == 0;
    public IReadOnlyList<DifferenceRange> Ranges { get; }
}
