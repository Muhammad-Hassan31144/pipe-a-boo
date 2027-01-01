using System.ComponentModel;
using PipeABoo.Core.Loading;
using PipeABoo.Core.Models;

namespace PipeABoo.Desktop.ViewModels;

public enum FilterAction { IncludePid, ExcludePid, IncludePipe, ExcludePipe }

public sealed class MainViewModel : INotifyPropertyChanged
{
    private FolderLoad load = new("", [], []);
    private LoadedRecord? selected;

    public event PropertyChangedEventHandler? PropertyChanged;
    public IReadOnlyList<LoadedRecord> Rows { get; private set; } = [];
    public IReadOnlyList<ImportIssue> Issues => load.Issues;
    public string DirectoryPath => load.Directory;
    public bool CanClear { get; private set; }
    public bool CanFilter => Selected is not null;
    public IReadOnlyList<HexRow> Bytes { get; private set; } = [];

    public LoadedRecord? Selected
    {
        get => selected;
        set
        {
            if (ReferenceEquals(value, selected)) return;
            selected = value;
            Bytes = value is null ? [] : HexRow.Format(value.Record.Payload);
            Changed(nameof(Selected));
            Changed(nameof(CanFilter));
            Changed(nameof(Bytes));
        }
    }

    // A failed folder open never replaces the last successful result.
    public void OpenFolder(string path) => Replace(FolderLoader.Load(path));

    public void Replace(FolderLoad result)
    {
        Selected = null;
        load = result;
        Changed(nameof(DirectoryPath));
        Changed(nameof(Issues));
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
        var previous = Selected;
        Rows = rows;
        CanClear = filtered;
        Changed(nameof(Rows));
        Changed(nameof(CanClear));
        // WPF may reset selection as ItemsSource changes. Restore only a visible row.
        Selected = previous is not null && rows.Contains(previous) ? previous : null;
    }

    private void Changed(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
