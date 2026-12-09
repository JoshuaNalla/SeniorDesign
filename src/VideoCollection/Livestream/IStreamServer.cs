namespace SeniorDesign.src.VideoCollection.Livestream;

/// <summary>What the server knows about the incoming stream.</summary>
public sealed record StreamServerStats(
    bool IsReceiving,     // a publisher (the camera) is connected and sending video
    long BytesReceived,
    int Readers);         // clients reading the stream, such as the preview or the ball tracker

/// <summary>The RTMP server the camera streams to. The real one is <see cref="MediaMtxServer"/>.</summary>
public interface IStreamServer : IAsyncDisposable
{
    bool IsRunning { get; }

    /// <summary>Where the camera publishes and where the app reads. Available after <see cref="StartAsync"/>.</summary>
    LivestreamEndpoints Endpoints { get; }

    /// <summary>A web page that plays the stream (for the live preview), or null if the server has none.</summary>
    string? PreviewPageUrl { get; }

    Task StartAsync(CancellationToken ct = default);
    Task StopAsync();

    /// <summary>Current stream stats, or null if the server can't be asked.</summary>
    Task<StreamServerStats?> GetStatsAsync(CancellationToken ct = default);
}
