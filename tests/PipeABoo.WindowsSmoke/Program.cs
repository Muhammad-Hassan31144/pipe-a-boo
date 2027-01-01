using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PipeABoo.Desktop.ViewModels;
using PipeABoo.Desktop.Views;

namespace PipeABoo.WindowsSmoke;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        var folder = Directory.CreateTempSubdirectory("pipe-a-boo-smoke-");
        try
        {
            // Use only disposable synthetic data. No file picker or private fixtures required.
            File.WriteAllBytes(Path.Combine(folder.FullName, "MAR1.tmp"),
                [42, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0x41, 0, 0, 0, 0x48, 0, 0x69, 0]);
            File.WriteAllBytes(Path.Combine(folder.FullName, "MAR2.tmp"),
                [43, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0x42, 0, 0, 0, 0x44]);
            File.WriteAllBytes(Path.Combine(folder.FullName, "MAR3.tmp"), [1, 2, 3]);

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var window = new MainWindow { ShowInTaskbar = false };
            try
            {
                window.Show();
                Exercise(window, folder.FullName);
            }
            finally
            {
                window.Close();
                app.Shutdown();
            }
            Console.WriteLine("PASS: WPF window, rows, hex, ASCII, filters and skipped files.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static void Exercise(MainWindow window, string folder)
    {
        var model = (MainViewModel)window.DataContext;
        var grid = (DataGrid)window.FindName("RecordGrid");
        var bytes = (DataGrid)window.FindName("ByteGrid");
        var issues = (DataGrid)window.FindName("IssueGrid");

        void Refresh()
        {
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
        }

        void SelectFirst()
        {
            grid.SetCurrentValue(DataGrid.SelectedItemProperty, grid.Items[0]);
            Refresh();
        }

        void Click(string name)
        {
            var button = (Button)window.FindName(name);
            Check(button.IsEnabled, name + " must be enabled");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Refresh();
        }

        model.OpenFolder(folder);
        Refresh();
        Check(grid.Items.Count == 2, "two valid rows");
        SelectFirst();
        Check(bytes.Items.Count == 1, "one displayed payload row");
        Check(Cell(grid, 1) == "42" && Cell(grid, 4) == "4", "PID and payload length");
        Check(Cell(bytes, 0) == "00000000" && Cell(bytes, 1) == "48 00 69 00"
              && Cell(bytes, 2) == "H.i.", "hex and ASCII cells");

        foreach (string action in new[] { "OnlyPid", "ExcludePid", "OnlyPipe", "ExcludePipe" })
        {
            SelectFirst();
            Click(action);
            bool excluded = action.StartsWith("Exclude", StringComparison.Ordinal);
            Check(grid.Items.Count == 1 && Cell(grid, 1) == (excluded ? "43" : "42"), action);
            if (excluded) Check(bytes.Items.Count == 0, "hidden records clear the payload");
            Click("Clear");
            Check(grid.Items.Count == 2, "clear filters");
        }

        ((TabControl)window.FindName("Details")).SelectedIndex = 1;
        Refresh();
        Check(issues.Items.Count == 1 && Cell(issues, 0) == "MAR3.tmp", "skipped file");
    }

    private static string? Cell(DataGrid grid, int column) =>
        (grid.Columns[column].GetCellContent(grid.Items[0]) as TextBlock)?.Text;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("WPF check failed: " + name);
    }
}
