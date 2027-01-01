using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using PipeABoo.Desktop.ViewModels;

namespace PipeABoo.Desktop.Views;

public partial class ComparisonView : UserControl
{
    public ComparisonView() => InitializeComponent();

    public event RoutedEventHandler? BackRequested;
    private void BackClick(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, e);

    private void PreviousClick(object sender, RoutedEventArgs e)
    {
        if (PairRows.DataContext is not ComparisonViewModel pair) return;
        pair.PreviousDifference();
        ShowCurrentRow();
    }

    private void NextClick(object sender, RoutedEventArgs e)
    {
        if (PairRows.DataContext is not ComparisonViewModel pair) return;
        pair.NextDifference();
        ShowCurrentRow();
    }

    private void RowsVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // Wait for the shared viewport to be measured before the first jump.
        if (PairRows.IsVisible)
            Dispatcher.InvokeAsync(ShowCurrentRow, DispatcherPriority.Loaded);
    }

    private void ShowCurrentRow()
    {
        if (!PairRows.IsVisible || PairRows.DataContext is not ComparisonViewModel pair) return;
        int? target = pair.CurrentRowIndex;
        PairRows.SelectedIndex = target ?? -1;
        // The virtualizing panel scrolls in rows. Avoid looking up a boxed row by value.
        if (PairRows.Template.FindName("Scroller", PairRows) is not ScrollViewer scroll) return;
        if (target is not int row)
            scroll.ScrollToTop();
        else if (row < scroll.VerticalOffset || row >= scroll.VerticalOffset + scroll.ViewportHeight)
            scroll.ScrollToVerticalOffset(Math.Max(0, row - Math.Floor(scroll.ViewportHeight / 2)));
    }
}

// Compare live bindings so recycled cells lose the outline when the cursor moves.
public sealed class CurrentByteConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is [int offset, int current] && offset == current;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
