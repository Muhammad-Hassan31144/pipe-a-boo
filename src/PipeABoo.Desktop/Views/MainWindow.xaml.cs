using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using PipeABoo.Core.Models;
using PipeABoo.Desktop.ViewModels;

namespace PipeABoo.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel model = new();
    private bool restoringSelection;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = model;
    }

    private async void OpenFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Choose a folder of MAR*.tmp recordings" };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            if (await model.OpenFolderAsync(dialog.FolderName))
                Details.SelectedIndex = model.Rows.Count == 0 && model.SkippedCount > 0 ? 1 : 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, error.Message, "Cannot open folder", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void CancelClick(object sender, RoutedEventArgs e) => model.CancelLoad();

    protected override void OnClosed(EventArgs e)
    {
        model.CancelLoad();
        base.OnClosed(e);
    }

    private void RecordsSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!restoringSelection)
            model.SetSelection(RecordGrid.SelectedItems.Cast<LoadedRecord>());
    }

    private void CompareClick(object sender, RoutedEventArgs e)
    {
        model.Compare();
        if (model.IsComparing) PairView.BackButton.Focus();
    }

    private void BackClick(object sender, RoutedEventArgs e)
    {
        model.Back();
        Compare.Focus();
    }

    private void SelectForMenu(object sender, MouseButtonEventArgs e)
    {
        // A context action operates on the clicked row, even within a multi-selection.
        RecordGrid.UnselectAll();
        RecordGrid.SelectedItem = ((DataGridRow)sender).Item;
    }

    private void FilterClick(object sender, RoutedEventArgs e) =>
        UpdateRows(() => model.Filter((FilterAction)((FrameworkElement)sender).Tag));

    private void ClearClick(object sender, RoutedEventArgs e) => UpdateRows(model.ClearFilters);

    private void UpdateRows(Action change)
    {
        // SelectedItems has no two-way binding. Reapply only rows retained by the filter.
        restoringSelection = true;
        try
        {
            change();
            RecordGrid.UnselectAll();
            foreach (var row in model.Selection) RecordGrid.SelectedItems.Add(row);
        }
        finally { restoringSelection = false; }
    }

    private void AboutClick(object sender, RoutedEventArgs e) =>
        MessageBox.Show(this,
            "pipe-a-boo • Offline viewer by Muhammad Hassan\n\n" +
            "Based on Luigi by Omer Yair and Or Safran.\nSpecial thanks to Omer Agmon.\n\n" +
            "github.com/OmerYa/Named-Pipe-Sniffer\nMIT license • Copyright (c) 2016 OmerYa",
            "About pipe-a-boo", MessageBoxButton.OK, MessageBoxImage.Information);
}
