namespace PipeABoo.Core.Models;

public sealed record PipeRecord(
    uint ProcessId,
    ulong PerformanceCounter,
    string PipeName,
    byte[] Payload)
{
    public int PayloadSize => Payload.Length;
}
