using System.ComponentModel;
using System.IO;
using PipeABoo.Core.Loading;
using PipeABoo.Core.Models;

namespace PipeABoo.Desktop.ViewModels;

public enum FilterAction { IncludePid, ExcludePid, IncludePipe, ExcludePipe }

public sealed class MainViewModel : INotifyPropertyChanged
{
    private FolderLoad load = new("", [], []);
    private readonly HashSet<LoadedRecord> visible = new(ReferenceEqualityComparer.Instance);

    private readonly Func<string, CancellationToken, Task<FolderLoad>> loadAsync;
    private CancellationTokenSource? active;

    public MainViewModel() : this((path, token) =>
        Task.Run(() => FolderLoader.Load(path, token), token)) { }

    internal MainViewModel(Func<string, CancellationToken, Task<FolderLoad>> loadAsync) =>
        this.loadAsync = loadAsync;

    public string PendingFolder { get; private set; } = "";
    public bool IsLoading => active is not null;
    public string FolderLabel => DirectoryPath.Length == 0 ? "No folder open" : DirectoryPath;
    public int SkippedCount => Issues.Count;
    public string RowSummary => $"{Rows.Count} of {load.Records.Count} " +
        (load.Records.Count == 1 ? "record" : "records");
    public string PayloadSizeText => Selected?.Record.PayloadSize switch
    {
        null => "",
        1 => "1 byte",
        int count => $"{count} bytes"
    };

    public string RecordsHint => Rows.Count > 0 ? ""
        : CanClear ? "No records match. Choose Clear filters to see all records."
        : DirectoryPath.Length == 0 ? (IsLoading ? "Loading recordings…" : "Open a folder to inspect MAR*.tmp recordings.")
        : SkippedCount > 0 ? "No readable records. Check Skipped files for details."
        : "No MAR*.tmp files found in this folder.";

    public string PayloadHint => Selected is null ? "Select a record to inspect its payload."
        : Bytes.Count == 0 ? "This record has an empty payload." : "";

    public event PropertyChangedEventHandler? PropertyChanged;
    public IReadOnlyList<LoadedRecord> Rows { get; private set; } = [];
    public IReadOnlyList<ImportIssue> Issues => load.Issues;
    public string DirectoryPath => load.Directory;
    public bool CanClear { get; private set; }
    public bool CanFilter => Selected is not null;
    public IReadOnlyList<HexRow> Bytes { get; private set; } = [];

    public IReadOnlyList<LoadedRecord> Selection { get; private set; } = [];
    public bool CanCompare => Selection.Count == 2;
    public ComparisonViewModel? Comparison { get; private set; }
    public bool IsComparing => Comparison is not null;
    public string SelectionHint => Selection.Count switch
    {
        0 => Rows.Count >= 2 ? "Ctrl+click two records to compare" : "",
        1 => Rows.Count >= 2 ? "Ctrl+click a second record to compare" : "",
        2 => "2 selected",
        int count => $"{count} selected · Select exactly 2 to compare"
    };

    public LoadedRecord? Selected
    {
        get => Selection.FirstOrDefault();
        set => SetSelection(value is null ? [] : [value]);
    }

    public void SetSelection(IEnumerable<LoadedRecord> items)
    {
        var previous = Selected;
        // A reload can produce equal-looking rows. Accept only objects from this visible set.
        Selection = items.Where(visible.Contains).DistinctBy(row => row.SourceFile).ToArray();
        Changed(nameof(Selection));
        Changed(nameof(CanCompare));
        Changed(nameof(SelectionHint));
        if (ReferenceEquals(previous, Selected)) return;
        Bytes = Selected is { } row ? HexRow.Format(row.Record.Payload) : [];
        Changed(nameof(Selected));
        Changed(nameof(CanFilter));
        Changed(nameof(Bytes));
        Changed(nameof(PayloadHint));
        Changed(nameof(PayloadSizeText));
    }

    public void Compare()
    {
        if (!CanCompare || IsComparing) return;
        Comparison = new ComparisonViewModel(Selection[0], Selection[1]);
        Changed(nameof(Comparison));
        Changed(nameof(IsComparing));
    }

    public void Back()
    {
        if (!IsComparing) return;
        Comparison = null;
        Changed(nameof(Comparison));
        Changed(nameof(IsComparing));
    }

    // Called on the UI thread. Only the folder read runs on a worker.
    public async Task<bool> OpenFolderAsync(string path)
    {
        using var request = new CancellationTokenSource();
        var previous = active;
        SetPending(request, path);
        previous?.Cancel();

        try
        {
            var result = await loadAsync(path, request.Token);
            // Reading a single file can outlive cancellation. Only the latest request may publish.
            if (active != request) return false;
            Replace(result);
            return true;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception error) when (active != request && (error is IOException or UnauthorizedAccessException))
        {
            return false;
        }
        finally
        {
            if (active == request) SetPending(null, "");
        }
    }

    public void CancelLoad()
    {
        if (active is not { } request) return;
        SetPending(null, "");
        request.Cancel();
    }

    private void SetPending(CancellationTokenSource? request, string path)
    {
        active = request;
        PendingFolder = path;
        Changed(nameof(PendingFolder));
        Changed(nameof(IsLoading));
        Changed(nameof(RecordsHint));
    }

    public void Replace(FolderLoad result)
    {
        Back();
        Selected = null;
        load = result;
        Changed(nameof(DirectoryPath));
        Changed(nameof(Issues));
        Changed(nameof(SkippedCount));
        Changed(nameof(FolderLabel));
        ClearFilters();
    }

    public void Filter(FilterAction action)
    {
        if (Selected is not { } target) return;

        bool Keep(LoadedRecord row) => action switch
        {
            FilterAction.IncludePid => row.Record.ProcessId == target.Record.ProcessId,
            FilterAction.ExcludePid => row.Record.ProcessId != target.Record.ProcessId,
            FilterAction.IncludePipe => row.Record.PipeName == target.Record.PipeName,
            FilterAction.ExcludePipe => row.Record.PipeName != target.Record.PipeName,
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        // Each additional filter narrows the currently visible rows.
        SetRows(Rows.Where(Keep).ToArray(), filtered: true);
    }

    public void ClearFilters() => SetRows(load.Records, filtered: false);

    private void SetRows(IReadOnlyList<LoadedRecord> rows, bool filtered)
    {
        var previous = Selection;
        Rows = rows;
        visible.Clear();
        visible.UnionWith(rows);
        CanClear = filtered;
        Changed(nameof(Rows));
        Changed(nameof(RecordsHint));
        Changed(nameof(RowSummary));
        Changed(nameof(CanClear));
        // WPF may clear SelectedItems when its ItemsSource changes.
        SetSelection(previous);
    }

    private void Changed(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
