using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace SeniorDesign.src.VideoCollection.Livestream;

/// <summary>
/// Where the camera publishes the stream and where the app reads it back.
/// MediaMTX takes RTMP in on port 1935 and serves the same path over RTSP on port 8554.
/// </summary>
public sealed record LivestreamEndpoints(string PublishUrl, string ReadUrl)
{
    public const string DefaultPath = "gopro";

    /// <param name="serverAddress">This PC's address on the Wi-Fi network the camera joined.</param>
    public static LivestreamEndpoints ForMediaMtx(string serverAddress, string path = DefaultPath, int rtmpPort = 1935, int rtspPort = 8554) =>
        new($"rtmp://{serverAddress}:{rtmpPort}/{path}", $"rtsp://127.0.0.1:{rtspPort}/{path}");
}

public static class LocalNetwork
{
    /// <summary>
    /// Best guess at this PC's IPv4 address on the Wi-Fi network the camera will join: an IPv4 address on an
    /// interface that is up, preferring wireless interfaces. Windows Mobile Hotspot is usually 192.168.137.1.
    /// Set COURTSIDE_LIVESTREAM_HOST to override the guess.
    /// </summary>
    public static string? FindServerAddress()
    {
        var overrideHost = Environment.GetEnvironmentVariable("COURTSIDE_LIVESTREAM_HOST");
        if (!string.IsNullOrWhiteSpace(overrideHost)) return overrideHost.Trim();

        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .OrderByDescending(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.ToString().StartsWith("169.254."))
            ?.ToString();
    }
}

/// <summary>
/// Runs MediaMTX (https://github.com/bluenviron/mediamtx), the RTMP server the camera streams to.
/// It is a single executable; point COURTSIDE_MEDIAMTX_PATH at it or put it on PATH.
///
/// Unless a config file is given, this writes a small one that turns on what the app uses: RTMP in,
/// RTSP out for the tracker, a WebRTC player page for the preview, and the local API for stats.
/// If something is already listening on the RTMP port (MediaMTX started by hand), that server is used instead.
/// </summary>
public sealed class MediaMtxServer : IStreamServer
{
    private readonly string _executablePath;
    private readonly string? _configPath;
    private readonly string? _serverAddress;
    private readonly HttpClient _api = new() { Timeout = TimeSpan.FromSeconds(2) };
    private Process? _process;
    private bool _usingExternalServer;
    private LivestreamEndpoints? _endpoints;

    /// <param name="serverAddress">This PC's address the camera can reach. Guessed with <see cref="LocalNetwork"/> if null.</param>
    public MediaMtxServer(string executablePath, string? configPath = null, string? serverAddress = null)
    {
        _executablePath = executablePath;
        _configPath = configPath;
        _serverAddress = serverAddress;
    }

    public string StreamPath { get; init; } = LivestreamEndpoints.DefaultPath;
    public int RtmpPort { get; init; } = 1935;
    public int RtspPort { get; init; } = 8554;
    public int WebRtcPort { get; init; } = 8889;
    public int ApiPort { get; init; } = 9997;
    public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public bool IsRunning => _usingExternalServer || _process is { HasExited: false };

    public LivestreamEndpoints Endpoints =>
        _endpoints ?? throw new InvalidOperationException("Start the stream server first.");

    public string? PreviewPageUrl => $"http://127.0.0.1:{WebRtcPort}/{StreamPath}/";

    public async Task StartAsync(CancellationToken ct = default)
    {
        var address = _serverAddress ?? LocalNetwork.FindServerAddress()
            ?? throw new InvalidOperationException(
                "Couldn't find this PC's network address. Join the Wi-Fi network or set COURTSIDE_LIVESTREAM_HOST.");
        _endpoints = LivestreamEndpoints.ForMediaMtx(address, StreamPath, RtmpPort, RtspPort);

        if (IsRunning) return;
        if (await IsPortOpenAsync(RtmpPort, ct))
        {
            CrashLog.Write("MediaMTX", $"Port {RtmpPort} is already in use; assuming MediaMTX is already running.");
            _usingExternalServer = true;
            return;
        }

        var startInfo = new ProcessStartInfo(_executablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add(_configPath ?? WriteConfig());

        try
        {
            _process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Could not start MediaMTX from \"{_executablePath}\".");
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new InvalidOperationException(
                $"Could not start MediaMTX from \"{_executablePath}\" ({e.Message}). Download it and set COURTSIDE_MEDIAMTX_PATH.", e);
        }
        _process.OutputDataReceived += (_, e) => { if (e.Data is not null) CrashLog.Write("MediaMTX", e.Data); };
        _process.ErrorDataReceived += (_, e) => { if (e.Data is not null) CrashLog.Write("MediaMTX", e.Data); };
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        // Ready once the RTMP port accepts connections.
        var deadline = DateTime.UtcNow + StartupTimeout;
        while (DateTime.UtcNow < deadline)
        {
            if (_process.HasExited)
                throw new InvalidOperationException($"MediaMTX exited on startup (code {_process.ExitCode}). See the crash log for its output.");
            if (await IsPortOpenAsync(RtmpPort, ct)) return;
            await Task.Delay(200, ct);
        }
        throw new TimeoutException($"MediaMTX did not open RTMP port {RtmpPort} within {StartupTimeout.TotalSeconds:0} s.");
    }

    public async Task<StreamServerStats?> GetStatsAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _api.GetAsync($"http://127.0.0.1:{ApiPort}/v3/paths/get/{StreamPath}", ct);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return new StreamServerStats(false, 0, 0);   // nobody has published to the path yet
            if (!response.IsSuccessStatusCode) return null;
            return ParsePathStats(await response.Content.ReadAsStringAsync(ct));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads MediaMTX's /v3/paths/get response. v1.22 renamed the fields (online, inboundBytes, readerCount);
    /// older versions only have ready, bytesReceived and readers, so fall back to those.
    /// </summary>
    public static StreamServerStats ParsePathStats(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var receiving = Bool(root, "online") ?? Bool(root, "available") ?? Bool(root, "ready") ?? false;
        var bytes = Long(root, "inboundBytes") ?? Long(root, "bytesReceived") ?? 0;
        var readers = Long(root, "readerCount")
            ?? (root.TryGetProperty("readers", out var list) && list.ValueKind == JsonValueKind.Array ? list.GetArrayLength() : 0);
        return new StreamServerStats(receiving, bytes, (int)readers);

        static bool? Bool(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;

        static long? Long(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : null;
    }

    /// <summary>The config this class writes when none is given. MediaMTX uses its defaults for anything not listed.</summary>
    public string BuildConfig() => $"""
        # Written by Courtside (MediaMtxServer) on every start. Keys checked against MediaMTX v1.22's mediamtx.yml.
        logLevel: info
        api: true
        apiAddress: 127.0.0.1:{ApiPort}
        rtmp: true
        rtmpAddress: :{RtmpPort}
        rtsp: true
        rtspAddress: :{RtspPort}
        webrtc: true
        webrtcAddress: :{WebRtcPort}
        hls: false
        srt: false
        paths:
          {StreamPath}:
        """;

    private string WriteConfig()
    {
        var path = Path.Combine(Path.GetTempPath(), "courtside-mediamtx.yml");
        File.WriteAllText(path, BuildConfig());
        return path;
    }

    public async Task StopAsync()
    {
        _usingExternalServer = false;
        if (_process is null) return;
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync();
        }
        _process.Dispose();
        _process = null;
    }

    private static async Task<bool> IsPortOpenAsync(int port, CancellationToken ct)
    {
        using var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync("127.0.0.1", port, ct);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _api.Dispose();
    }
}
