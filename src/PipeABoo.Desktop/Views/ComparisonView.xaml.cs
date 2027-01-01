using System.Windows;
using System.Windows.Controls;

namespace PipeABoo.Desktop.Views;

public partial class ComparisonView : UserControl
{
    public ComparisonView() => InitializeComponent();

    public event RoutedEventHandler? BackRequested;
    private void BackClick(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, e);
}
