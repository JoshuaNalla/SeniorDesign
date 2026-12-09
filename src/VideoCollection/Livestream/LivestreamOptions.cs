using OpenGopro;

namespace SeniorDesign.src.VideoCollection.Livestream;

/// <summary>
/// What the camera should stream, and where. The defaults favour ball tracking:
/// 1080p, the Linear lens (no fisheye bending of the ball's path), and a high bitrate so a small ball
/// survives compression. Lower the bitrates if the Wi-Fi link can't carry them.
/// </summary>
public sealed record LivestreamOptions(string RtmpUrl)
{
    /// <summary>The camera accepts bitrates from 800 to 8000 Kbps.</summary>
    public const int MinAllowedBitrateKbps = 800;
    public const int MaxAllowedBitrateKbps = 8000;

    /// <summary>Also record the stream to the SD card. The SD copy is at stream quality but never went over Wi-Fi.</summary>
    public bool SaveToSdCard { get; init; } = true;
    public EnumWindowSize Resolution { get; init; } = EnumWindowSize.WindowSize1080;
    public EnumLens Lens { get; init; } = EnumLens.LensLinear;
    public int MinBitrateKbps { get; init; } = 4000;
    public int MaxBitrateKbps { get; init; } = 8000;
    public int StartingBitrateKbps { get; init; } = 6000;

    public void Validate()
    {
        if (!Uri.TryCreate(RtmpUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("rtmp" or "rtmps"))
            throw new ArgumentException($"\"{RtmpUrl}\" is not an rtmp:// or rtmps:// URL.", nameof(RtmpUrl));

        if (MinBitrateKbps < MinAllowedBitrateKbps || MaxBitrateKbps > MaxAllowedBitrateKbps)
            throw new ArgumentOutOfRangeException(nameof(MinBitrateKbps),
                $"Bitrates must be between {MinAllowedBitrateKbps} and {MaxAllowedBitrateKbps} Kbps.");

        if (!(MinBitrateKbps <= StartingBitrateKbps && StartingBitrateKbps <= MaxBitrateKbps))
            throw new ArgumentOutOfRangeException(nameof(StartingBitrateKbps),
                "The starting bitrate must be between the minimum and maximum bitrates.");
    }

    public RequestSetLiveStreamMode ToRequest() => new()
    {
        Url = RtmpUrl,
        Encode = SaveToSdCard,
        WindowSize = Resolution,
        Lens = Lens,
        MinimumBitrate = MinBitrateKbps,
        MaximumBitrate = MaxBitrateKbps,
        StartingBitrate = StartingBitrateKbps,
    };
}
