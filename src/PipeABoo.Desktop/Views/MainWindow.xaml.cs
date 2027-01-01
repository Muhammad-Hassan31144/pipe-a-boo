using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using PipeABoo.Desktop.ViewModels;

namespace PipeABoo.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel model = new();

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

    private void SelectForMenu(object sender, MouseButtonEventArgs e) =>
        RecordGrid.SetCurrentValue(DataGrid.SelectedItemProperty, ((DataGridRow)sender).Item);

    private void FilterClick(object sender, RoutedEventArgs e) =>
        model.Filter((FilterAction)((FrameworkElement)sender).Tag);

    private void ClearClick(object sender, RoutedEventArgs e) => model.ClearFilters();

    private void AboutClick(object sender, RoutedEventArgs e) =>
        MessageBox.Show(this,
            "pipe-a-boo • Offline viewer by Muhammad Hassan\n\n" +
            "Based on Luigi by Omer Yair and Or Safran.\nSpecial thanks to Omer Agmon.\n\n" +
            "github.com/OmerYa/Named-Pipe-Sniffer\nMIT license • Copyright (c) 2016 OmerYa",
            "About pipe-a-boo", MessageBoxButton.OK, MessageBoxImage.Information);
}
