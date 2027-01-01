namespace PipeABoo.Core.Models;

public sealed record LoadedRecord(string SourceFile, PipeRecord Record);

public sealed record ImportIssue(string SourceFile, string Reason);

public sealed record FolderLoad(
    string Directory,
    IReadOnlyList<LoadedRecord> Records,
    IReadOnlyList<ImportIssue> Issues)
{
    public int MatchedCount => Records.Count + Issues.Count;
}
