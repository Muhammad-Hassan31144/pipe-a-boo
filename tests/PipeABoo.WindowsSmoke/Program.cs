using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
                [43, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0x42, 0, 0, 0, 0x48, 0, 0x6F, 0, 0x21, 0]);
            File.WriteAllBytes(Path.Combine(folder.FullName, "MAR3.tmp"), [1, 2, 3]);

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var window = new MainWindow { ShowInTaskbar = false };
            window.Loaded += async (_, _) =>
            {
                try
                {
                    await Exercise(window, folder.FullName);
                    Console.WriteLine("PASS: WPF window, async import, counts, hex, text views, decoding warnings, filters, search, comparison, difference navigation, Back and reload.");
                    app.Shutdown(0);
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine(error);
                    app.Shutdown(1);
                }
            };
            return app.Run(window);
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

    private static async Task Exercise(MainWindow window, string folder)
    {
        var model = (MainViewModel)window.DataContext;
        var grid = (DataGrid)window.FindName("RecordGrid");
        var bytes = (DataGrid)window.FindName("ByteGrid");
        var issues = (DataGrid)window.FindName("IssueGrid");
        var search = (TextBox)window.FindName("SearchBox");
        var details = (TabControl)window.FindName("Details");

        void Refresh()
        {
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
        }

        void Search(string query)
        {
            // Edit the control through its text container so the binding stays attached.
            search.SelectAll();
            search.SelectedText = query;
            Refresh();
            Check(search.Text == query && model.SearchText == query, "live search binding");
        }

        void SelectTab(string name)
        {
            details.SelectedItem = window.FindName(name);
            Refresh();
        }

        void CheckText(string tab, string expected, string? warning = null)
        {
            SelectTab(tab);
            var box = Descendants<TextBox>(details).Single(t => t.Name == "DecodedPayload");
            var message = Descendants<TextBlock>(details).Single(t => t.Name == "DecodeWarning");
            Check(box.IsVisible && box.IsReadOnly && box.Text == expected, tab + " displayed text");
            Check(warning is null ? !message.IsVisible && message.Text == ""
                : message.IsVisible && message.Text.Contains(warning), tab + " warning");
        }

        void SelectFirst()
        {
            grid.SetCurrentValue(DataGrid.SelectedItemProperty, grid.Items[0]);
            Refresh();
        }

        void Click(string name, FrameworkElement? scope = null)
        {
            var button = (Button)(scope ?? window).FindName(name);
            Check(button.IsEnabled, name + " must be enabled");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Refresh();
        }

        Check(window.Icon is not null, "window icon");
        Check(!search.IsEnabled, "search disabled before loading");
        Check(await model.OpenFolderAsync(folder).WaitAsync(TimeSpan.FromSeconds(15)), "folder published");
        Refresh();
        Check(grid.Items.Count == 2, "two valid rows");
        string Text(string name) => ((TextBlock)window.FindName(name)).Text;
        Check(Text("FolderPath") == folder, "active folder");
        Check(Text("SkippedBadge") == "1" && Text("VisibleCount") == "2 of 2 records", "counts");
        SelectFirst();
        Check(Text("SelectedSize") == "4 bytes", "selected byte count");
        Check(bytes.Items.Count == 1, "one displayed payload row");
        Check(Cell(grid, 1) == "42" && Cell(grid, 4) == "4", "PID and payload length");
        Check(Cell(bytes, 0) == "00000000" && Cell(bytes, 1) == "48 00 69 00"
              && Cell(bytes, 2) == "H.i.", "hex and ASCII cells");

        CheckText("AsciiTab", "H␀i␀");
        CheckText("Utf8Tab", "H␀i␀");
        CheckText("Utf16Tab", "Hi");
        SelectTab("PayloadTab");
        Check(Cell(bytes, 1) == "48 00 69 00" && Text("SelectedSize") == "4 bytes", "raw data after switching");

        var compare = (Button)window.FindName("Compare");
        var pair = (ComparisonView)window.FindName("PairView");
        Check(!compare.IsEnabled && !pair.IsVisible, "single selection");
        grid.SelectedItems.Add(grid.Items[1]);
        Refresh();
        Click("Compare");
        Check(pair.IsVisible && !grid.IsVisible, "comparison opens");
        Check(((TextBlock)pair.FindName("Summary")).Text == "3 differences", "comparison summary");
        var list = (ListBox)pair.FindName("PairRows");
        var previous = (Button)pair.FindName("PreviousButton");
        var next = (Button)pair.FindName("NextButton");
        var position = (TextBlock)pair.FindName("Position");

        void CheckPosition(int number, int total, int offset)
        {
            Check(position.Text == $"{number} of {total}  ·  0x{offset:X8}", "navigation position");
            Check(previous.IsEnabled == (number > 1) && next.IsEnabled == (number < total), "navigation bounds");
            int row = offset / ComparisonRow.Width;
            var viewport = (ScrollViewer)list.Template.FindName("Scroller", list);
            Check(list.SelectedIndex == row && viewport.VerticalOffset <= row &&
                row < viewport.VerticalOffset + viewport.ViewportHeight, "active row in view");
            var marked = Descendants<Border>(list).Where(tile => tile.IsVisible &&
                tile.DataContext is ComparisonCell && tile.BorderThickness == new Thickness(2)).ToArray();
            Check(marked.Length == 2 && marked.All(tile => ((ComparisonCell)tile.DataContext).Offset == offset),
                "exactly the active byte on each side is outlined");
        }

        Check(list.Items.Count == 1, "one aligned row");
        var labels = Descendants<TextBlock>(pair).Select(block => block.Text).ToList();
        foreach (string label in new[] { "MAR1.tmp", "MAR2.tmp", "00000000", "H.i.––", "H.o.!.",
                     "■  3 equal", "■  1 changed", "■  0 only in A", "■  2 only in B" })
            Check(labels.Contains(label), "rendered " + label);
        var cells = Descendants<TextBlock>(list).Where(block => block.DataContext is ComparisonCell).ToArray();
        Check(cells.Select(cell => cell.Text).SequenceEqual(new[]
            { "48", "00", "69", "00", "–", "–", "48", "00", "6F", "00", "21", "00" }), "actual byte cells");
        Check(cells[2].TextDecorations.Count > 0 && cells[8].TextDecorations.Count > 0, "both changes underlined");
        Check(!Equals(cells[11].Foreground, cells[5].Foreground), "trailing zero and missing byte have distinct styles");
        CheckPosition(1, 3, 2);
        Click("NextButton", pair);
        CheckPosition(2, 3, 4);
        Click("NextButton", pair);
        CheckPosition(3, 3, 5);
        Click("PreviousButton", pair);
        CheckPosition(2, 3, 4);
        Click("BackButton", pair);
        Check(grid.IsVisible && !pair.IsVisible && grid.SelectedItems.Count == 2 && compare.IsEnabled,
            "Back retains both selections");
        Search("a");
        Check(grid.Items.Count == 1 && Cell(grid, 1) == "42" && grid.SelectedItems.Count == 1 &&
            !compare.IsEnabled, "case-insensitive pipe search drops hidden selection");
        Click("ClearSearch");
        Check(search.Text == "" && grid.Items.Count == 2 && grid.SelectedItems.Count == 1 &&
            !compare.IsEnabled, "clear search does not reselect hidden rows");
        Search("4");
        Check(grid.Items.Count == 0 && Text("RecordsHint").Contains("search") && search.IsEnabled &&
            Text("VisibleCount") == "0 of 2 records" && Text("SkippedBadge") == "1", "partial PID and empty state");
        Search("43");
        Check(grid.Items.Count == 1 && Cell(grid, 1) == "43", "exact PID");
        Click("ClearSearch");
        SelectFirst();
        grid.SelectedItems.Add(grid.Items[1]);
        Refresh();
        Click("OnlyPid");
        Check(!compare.IsEnabled && grid.SelectedItems.Count == 1, "hidden row loses eligibility");
        Search("b");
        Check(grid.Items.Count == 0, "search respects PID filter");
        Click("ClearSearch");
        Check(grid.Items.Count == 1 && model.CanClear && Cell(grid, 1) == "42", "clear search preserves filter");
        Search("b");
        Click("Clear");
        Check(grid.Items.Count == 1 && Cell(grid, 1) == "43" && search.Text == "b", "clear filters preserves search");
        Click("ClearSearch");
        SelectFirst();
        grid.SelectedItems.Add(grid.Items[1]);
        Refresh();
        Click("OnlyPid");
        Click("Clear");
        Check(!compare.IsEnabled && grid.SelectedItems.Count == 1, "clearing filters keeps only surviving selection");

        foreach (string action in new[] { "OnlyPid", "ExcludePid", "OnlyPipe", "ExcludePipe" })
        {
            SelectFirst();
            Click(action);
            bool excluded = action.StartsWith("Exclude", StringComparison.Ordinal);
            Check(grid.Items.Count == 1 && Cell(grid, 1) == (excluded ? "43" : "42"), action);
            Check(Text("VisibleCount") == "1 of 2 records", "filtered count");
            if (excluded) Check(bytes.Items.Count == 0, "hidden records clear the payload");
            Click("Clear");
            Check(grid.Items.Count == 2, "clear filters");
        }

        SelectTab("SkippedTab");
        Check(issues.Items.Count == 1 && Cell(issues, 0) == "MAR3.tmp", "skipped file");
        // Exercise Back with a non-zero scroll position, a filter and a user-defined sort.
        string many = Directory.CreateDirectory(Path.Combine(folder, "many")).FullName;
        for (int i = 0; i < 48; i++)
            File.Copy(Path.Combine(folder, "MAR1.tmp"), Path.Combine(many, $"MAR{i:D2}.tmp"));
        File.Copy(Path.Combine(folder, "MAR2.tmp"), Path.Combine(many, "MAR99.tmp"));
        Check(await model.OpenFolderAsync(many), "load scroll example");
        Refresh();
        SelectFirst();
        Click("OnlyPid");
        grid.UnselectAll();
        grid.Items.SortDescriptions.Add(new SortDescription("SourceFile", ListSortDirection.Descending));
        Refresh();
        Search("42");
        Check(grid.Items.Count == 48 && grid.Items.SortDescriptions.Count == 1 &&
            Cell(grid, 0) == "MAR47.tmp", "search keeps descending sort");
        var scroll = Descendants<ScrollViewer>(grid).First();
        scroll.ScrollToVerticalOffset(10);
        Refresh();
        grid.SelectedItems.Add(grid.Items[11]);
        grid.SelectedItems.Add(grid.Items[12]);
        grid.SelectedItems.Add(grid.Items[13]);
        Refresh();
        Check(!compare.IsEnabled, "third selection disables Compare");
        grid.SelectedItems.Remove(grid.Items[13]);
        Refresh();
        var before = scroll.VerticalOffset;
        Check(before > 0, "scroll position before comparison");
        Click("Compare");
        Check(((TextBlock)pair.FindName("Summary")).Text == "Identical payloads", "identical example");
        Check(!previous.IsEnabled && !next.IsEnabled && position.Text == "" && list.SelectedIndex == -1,
            "identical pair clears navigation");
        Click("BackButton", pair);
        Check(search.Text == "42" && scroll.VerticalOffset == before && grid.Items.SortDescriptions.Count == 1 &&
            grid.SelectedItems.Count == 2 && grid.Items.Count == 48 && model.CanClear, "inspector state after Back");
        Click("Compare");
        string empty = Directory.CreateDirectory(Path.Combine(folder, "empty")).FullName;
        Check(await model.OpenFolderAsync(empty).WaitAsync(TimeSpan.FromSeconds(15)), "empty folder");
        Refresh();
        Check(!pair.IsVisible && !compare.IsEnabled && model.Comparison is null, "reload dismisses old comparison");
        Check(search.Text == "" && !search.IsEnabled, "replacement folder clears search");
        Check(grid.Items.Count == 0 && issues.Items.Count == 0 && bytes.Items.Count == 0, "no stale rows");
        Check(Text("SkippedBadge") == "0" && Text("SelectedSize") == "", "no stale metadata");
        Check(Text("FolderPath") == empty, "new active folder");

        // Malformed payload bytes are display warnings, not bad recording headers.
        string textFolder = Directory.CreateDirectory(Path.Combine(folder, "text")).FullName;
        byte[] header = [42, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0x58, 0, 0, 0];
        File.WriteAllBytes(Path.Combine(textFolder, "MAR1.tmp"), [.. header, 0xC3, 0xA9]);
        File.WriteAllBytes(Path.Combine(textFolder, "MAR2.tmp"), [.. header, 0x41, 0xFF, 0x42]);
        Check(await model.OpenFolderAsync(textFolder), "load text examples");
        Refresh();
        SelectFirst();
        CheckText("AsciiTab", "��", "Invalid ASCII at byte 0x00000000");
        CheckText("Utf8Tab", "é");
        grid.SelectedItem = grid.Items[1];
        Refresh();
        CheckText("Utf8Tab", "A�B", "Invalid UTF-8 at byte 0x00000001");
        CheckText("Utf16Tab", "\uFF41�", "Invalid UTF-16LE at byte 0x00000002");
        SelectTab("PayloadTab");
        Check(Cell(bytes, 1) == "41 FF 42" && Text("SkippedBadge") == "0", "malformed text retains raw bytes");

        // First target is below the fold. Cross a row boundary, skip a large gap and reach an extra zero.
        string jumps = Directory.CreateDirectory(Path.Combine(folder, "jumps")).FullName;
        byte[] a = new byte[2048];
        byte[] b = new byte[2049];
        b[0x107] = b[0x108] = b[0x600] = 1;
        File.WriteAllBytes(Path.Combine(jumps, "MAR1.tmp"), [.. header, .. a]);
        File.WriteAllBytes(Path.Combine(jumps, "MAR2.tmp"), [.. header, .. b]);
        a[0x780] = 1;
        File.WriteAllBytes(Path.Combine(jumps, "MAR3.tmp"), [.. header, .. a]);
        Check(await model.OpenFolderAsync(jumps), "load navigation examples");
        Refresh();
        SelectFirst();
        grid.SelectedItems.Add(grid.Items[1]);
        Refresh();
        Click("Compare");
        CheckPosition(1, 4, 0x107);
        Click("NextButton", pair);
        CheckPosition(2, 4, 0x108);
        Click("NextButton", pair);
        CheckPosition(3, 4, 0x600);
        Click("NextButton", pair);
        CheckPosition(4, 4, 0x800);
        Click("PreviousButton", pair);
        CheckPosition(3, 4, 0x600);
        Click("PreviousButton", pair);
        CheckPosition(2, 4, 0x108);
        Click("BackButton", pair);
        grid.SelectedItems.Remove(grid.Items[1]);
        grid.SelectedItems.Add(grid.Items[2]);
        Refresh();
        Click("Compare");
        CheckPosition(1, 1, 0x780);
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T item) yield return item;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    private static string? Cell(DataGrid grid, int column) =>
        (grid.Columns[column].GetCellContent(grid.Items[0]) as TextBlock)?.Text;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("WPF check failed: " + name);
    }
}
