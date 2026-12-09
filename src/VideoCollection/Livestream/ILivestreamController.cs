using OpenGopro;

namespace SeniorDesign.src.VideoCollection.Livestream;

public enum LivestreamState
{
    Disconnected,   // no BLE link to the camera
    Connecting,     // finding and pairing the camera over BLE
    Connected,      // BLE link up; the camera is not on the shared Wi-Fi network yet
    JoiningWifi,    // asking the camera to join the network the RTMP server is on
    WifiReady,      // the camera is on the network and can stream
    Configuring,    // sending the RTMP URL and stream settings; waiting for the camera to be ready
    Starting,       // shutter pressed; waiting for the first frames to reach the server
    Streaming,      // live, and recording to SD if SaveToSdCard is on
    Stopping,
}

/// <summary>The camera's last reported livestream status.</summary>
public sealed record LivestreamStatus(
    EnumLiveStreamStatus State,
    EnumLiveStreamError Error,
    bool IsSavingToSd,          // live_stream_encode: the camera is writing the stream to its SD card
    int BitrateKbps,
    bool? CanSaveToSd = null,   // live_stream_encode_supported; null until the camera says
    int? CameraMinBitrateKbps = null,
    int? CameraMaxBitrateKbps = null)
{
    public static LivestreamStatus Idle { get; } =
        new(EnumLiveStreamStatus.LiveStreamStateIdle, EnumLiveStreamError.LiveStreamErrorNone, false, 0);
}

/// <summary>
/// Drives a GoPro's RTMP livestream: connect over BLE, put the camera on a Wi-Fi network,
/// then start and stop the stream. Methods throw on failure and leave <see cref="Error"/> set.
/// </summary>
public interface ILivestreamController : IAsyncDisposable
{
    LivestreamState State { get; }
    LivestreamStatus? CameraStatus { get; }
    string? Error { get; }

    /// <summary>Raised whenever State, CameraStatus or Error changes. May fire on a background thread.</summary>
    event Action? Changed;

    Task ConnectAsync(CancellationToken ct = default);

    /// <summary>Puts the camera on the Wi-Fi network the RTMP server is reachable on.</summary>
    Task JoinWifiAsync(string ssid, string password, CancellationToken ct = default);

    Task StartAsync(LivestreamOptions options, CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default);
}
