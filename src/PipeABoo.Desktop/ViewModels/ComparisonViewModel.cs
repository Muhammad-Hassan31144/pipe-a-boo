using System.ComponentModel;
using PipeABoo.Core.Analysis;
using PipeABoo.Core.Models;

namespace PipeABoo.Desktop.ViewModels;

public sealed class ComparisonViewModel : INotifyPropertyChanged
{
    // Walk the existing ranges without expanding long runs into individual offsets.
    private int rangeIndex;
    private int indexInRange;

    public event PropertyChangedEventHandler? PropertyChanged;
    public int DifferenceNumber { get; private set; }
    public int? CurrentOffset => Result.IsIdentical ? null : Result.Ranges[rangeIndex].Offset + indexInRange;
    public int? CurrentRowIndex => CurrentOffset / ComparisonRow.Width;
    public bool CanPrevious => DifferenceNumber > 1;
    public bool CanNext => DifferenceNumber < Result.TotalDifferences;
    public string NavigationLabel => CurrentOffset is int offset
        ? $"{DifferenceNumber} of {Result.TotalDifferences}  ·  0x{offset:X8}" : "";

    public LoadedRecord Left { get; }
    public LoadedRecord Right { get; }
    public DiffResult Result { get; }
    public IReadOnlyList<ComparisonRow> Rows { get; }
    public string EmptyHint => Rows.Count == 0 ? "Both payloads are empty." : "";
    public string Summary => Result.TotalDifferences switch
    {
        0 => "Identical payloads",
        1 => "1 difference",
        int count => $"{count} differences"
    };

    public ComparisonViewModel(LoadedRecord left, LoadedRecord right)
    {
        Left = left;
        Right = right;
        Result = BinaryComparer.Compare(left.Record.Payload, right.Record.Payload);
        DifferenceNumber = Result.IsIdentical ? 0 : 1;

        // Index the F06 ranges once. Only format cells that the virtualized view requests.
        int length = Math.Max(left.Record.PayloadSize, right.Record.PayloadSize);
        var rows = new ComparisonRow[(int)Math.Ceiling(length / (double)ComparisonRow.Width)];
        int range = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            int start = i * ComparisonRow.Width;
            while (range < Result.Ranges.Count &&
                   Result.Ranges[range].Offset + Result.Ranges[range].Length <= start)
                range++;
            rows[i] = new ComparisonRow(this, start, range);
        }
        Rows = rows;
    }

    public void NextDifference()
    {
        if (!CanNext) return;
        indexInRange++;
        if (indexInRange == Result.Ranges[rangeIndex].Length)
        {
            rangeIndex++;
            indexInRange = 0;
        }
        DifferenceNumber++;
        NotifyPosition();
    }

    public void PreviousDifference()
    {
        if (!CanPrevious) return;
        if (indexInRange == 0)
        {
            rangeIndex--;
            indexInRange = Result.Ranges[rangeIndex].Length;
        }
        indexInRange--;
        DifferenceNumber--;
        NotifyPosition();
    }

    private void NotifyPosition()
    {
        void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        Changed(nameof(CurrentOffset));
        Changed(nameof(CurrentRowIndex));
        Changed(nameof(DifferenceNumber));
        Changed(nameof(NavigationLabel));
        Changed(nameof(CanPrevious));
        Changed(nameof(CanNext));
    }
}

public sealed record ComparisonCell(int Offset, string Hex, DifferenceKind? Kind, bool IsMissing, string Description);
public sealed record ComparisonSide(ComparisonCell[] Cells, string Ascii);

public readonly struct ComparisonRow(ComparisonViewModel pair, int start, int firstRange)
{
    public const int Width = 8;
    public string Offset => start.ToString("X8");
    public ComparisonSide Left => Format(pair.Left.Record.Payload);
    public ComparisonSide Right => Format(pair.Right.Record.Payload);

    private ComparisonSide Format(byte[] bytes)
    {
        int length = Math.Max(pair.Left.Record.PayloadSize, pair.Right.Record.PayloadSize);
        int count = Math.Min(Width, length - start);
        var cells = new ComparisonCell[count];
        Span<char> ascii = stackalloc char[count];
        var ranges = pair.Result.Ranges;
        int r = firstRange;
        for (int i = 0; i < count; i++)
        {
            int offset = start + i;
            if (r < ranges.Count && ranges[r].Offset + ranges[r].Length <= offset) r++;
            DifferenceKind? kind = r < ranges.Count && ranges[r].Offset <= offset ? ranges[r].Kind : null;
            bool missing = offset >= bytes.Length;
            string hex = missing ? "–" : bytes[offset].ToString("X2");
            ascii[i] = missing ? '–' : bytes[offset] is >= 32 and <= 126 ? (char)bytes[offset] : '.';
            string label = kind switch
            {
                DifferenceKind.Changed => "changed",
                DifferenceKind.OnlyLeft => "only in A",
                DifferenceKind.OnlyRight => "only in B",
                _ => "equal"
            };
            cells[i] = new ComparisonCell(offset, hex, kind, missing,
                $"0x{offset:X8}  ·  {(missing ? "missing" : hex)}  ·  {label}");
        }
        return new ComparisonSide(cells, new string(ascii));
    }
}
