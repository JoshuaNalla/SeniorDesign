namespace SeniorDesign.src.VideoCollection;

public sealed record RecordedVideoMetadata(
    string FilePath,
    string FileType,
    double SizeKb,
    double LengthSeconds,
    int ResolutionWidth,
    int ResolutionHeight,
    double FrameRate,
    DateTime RecordedAtUtc);

/// <summary>
/// Persists recorded video clip metadata and retrieves the most recently saved clip path.
/// </summary>
public interface IRecordedVideoStore
{
    Task SaveVideoAsync(RecordedVideoMetadata video, CancellationToken ct = default);
    Task<string?> GetLatestVideoFilePathAsync(CancellationToken ct = default);
}
