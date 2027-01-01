using PipeABoo.Core.Models;
using PipeABoo.Core.Parsing;

namespace PipeABoo.Core.Loading;

public static class FolderLoader
{
    /// <summary>
    /// Reads one folder without changing its files. Directory errors and cancellation
    /// propagate to the caller. Only individual recording failures become issues.
    /// </summary>
    public static FolderLoad Load(string directory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string folder = Path.GetFullPath(directory);
        var records = new List<LoadedRecord>();
        var issues = new List<ImportIssue>();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint,
            MatchCasing = MatchCasing.CaseInsensitive,
            MatchType = MatchType.Simple
        };

        foreach (string path in Directory.EnumerateFiles(folder, "MAR*.tmp", options))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string name = Path.GetFileName(path);
            try
            {
                PipeRecord record;
                using (var stream = File.OpenRead(path))
                    record = CaptureReader.Read(stream);

                records.Add(new LoadedRecord(name, record));
            }
            catch (InvalidDataException error)
            {
                issues.Add(new ImportIssue(name, error.Message));
            }
            catch (UnauthorizedAccessException)
            {
                issues.Add(new ImportIssue(name, "Access denied."));
            }
            catch (IOException)
            {
                issues.Add(new ImportIssue(name, "Could not open or read recording."));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        records.Sort((a, b) =>
        {
            int order = a.Record.PerformanceCounter.CompareTo(b.Record.PerformanceCounter);
            return order != 0 ? order : StringComparer.Ordinal.Compare(a.SourceFile, b.SourceFile);
        });
        issues.Sort((a, b) => StringComparer.Ordinal.Compare(a.SourceFile, b.SourceFile));
        cancellationToken.ThrowIfCancellationRequested();
        return new FolderLoad(folder, records.AsReadOnly(), issues.AsReadOnly());
    }
}
