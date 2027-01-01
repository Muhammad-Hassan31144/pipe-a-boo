using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using PipeABoo.Core.Analysis;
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
                Details.SelectedItem = model.Rows.Count == 0 && model.SkippedCount > 0 ? SkippedTab : PayloadTab;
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

    private void DetailsChanged(object sender, SelectionChangedEventArgs e)
    {
        // The nested data grids also raise SelectionChanged.
        if (e.OriginalSource != sender) return;
        var tab = ((TabControl)sender).SelectedItem as TabItem;
        model.TextMode = tab?.Tag as PayloadEncoding?;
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

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        if (model.IsComparing || !model.CanSearch) return;
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocusWithin && model.HasSearch)
        {
            SearchBox.Clear();
            e.Handled = true;
        }
    }

    private void ClearSearchClick(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        var box = (TextBox)sender;
        if (box.Text == model.SearchText || box.GetBindingExpression(TextBox.TextProperty) is not { } binding) return;
        // Keep WPF's temporary deselection during an ItemsSource swap out of the model.
        UpdateRows(binding.UpdateSource);
    }

    private void FilterClick(object sender, RoutedEventArgs e) =>
        UpdateRows(() => model.Filter((FilterAction)((FrameworkElement)sender).Tag));

    private void ClearClick(object sender, RoutedEventArgs e) => UpdateRows(model.ClearFilters);

    private void UpdateRows(Action change)
    {
        // Changing the search replaces ItemsSource. Preserve the grid's sort and surviving selections.
        var sorting = RecordGrid.Items.SortDescriptions.ToArray();
        restoringSelection = true;
        try
        {
            change();
            if (!RecordGrid.Items.SortDescriptions.SequenceEqual(sorting))
            {
                using (RecordGrid.Items.DeferRefresh())
                {
                    RecordGrid.Items.SortDescriptions.Clear();
                    foreach (var sort in sorting) RecordGrid.Items.SortDescriptions.Add(sort);
                }
                foreach (var column in RecordGrid.Columns)
                    column.SortDirection = sorting.Where(s => s.PropertyName == column.SortMemberPath)
                        .Select(s => (System.ComponentModel.ListSortDirection?)s.Direction).FirstOrDefault();
            }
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
