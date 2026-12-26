namespace ChristmasBox.Models;

public sealed record VideoImportProgress(long BytesCopied, long? TotalBytes, bool IsValidating = false)
{
    public double Fraction => TotalBytes is > 0 ? Math.Clamp((double)BytesCopied / TotalBytes.Value, 0, 1) : 0;

    public string Description => IsValidating
        ? "Video controleren…"
        : $"Video kopiëren: {BytesCopied / (1024d * 1024):F1} MB"
          + (TotalBytes is > 0 ? $" van {TotalBytes.Value / (1024d * 1024):F1} MB" : string.Empty);
}
