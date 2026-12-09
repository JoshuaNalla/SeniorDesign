using System.Threading.Channels;
using Emgu.CV;
using Emgu.CV.CvEnum;

namespace SeniorDesign.src.ImageProcessing.Tracking;

/// <summary>The result for one processed frame.</summary>
public sealed record BallTrackPoint(
    long FrameIndex,
    DateTimeOffset ReceivedAt,   // when this PC read the frame; subtract the stream delay to line up with sensor data
    TimeSpan StreamPosition,     // the frame's timestamp inside the stream
    IReadOnlyList<BallDetection> Detections,
    TrackedBall? Ball);

/// <summary>
/// Reads the livestream (the RTSP URL MediaMTX serves), runs the detector on each frame, and feeds the tracker.
///
/// Reading and detecting run on separate tasks with a one-frame buffer between them. If the detector is slower
/// than the stream, old frames are dropped instead of queuing up, so the results stay live instead of falling
/// further and further behind. Dropped frames still count in <see cref="BallTrackPoint.FrameIndex"/>.
/// </summary>
public sealed class LiveBallTrackingPipeline : IAsyncDisposable
{
    private readonly string _streamUrl;
    private readonly IBallDetector _detector;
    private readonly BallTracker _tracker;
    private readonly TimeProvider _time;
    private CancellationTokenSource? _cts;
    private Task? _running;
    private DateTimeOffset _startedAt;

    public LiveBallTrackingPipeline(string streamUrl, IBallDetector detector, BallTracker? tracker = null, TimeProvider? time = null)
    {
        _streamUrl = streamUrl;
        _detector = detector;
        _tracker = tracker ?? new BallTracker();
        _time = time ?? TimeProvider.System;
    }

    /// <summary>How long to wait before reopening the stream after it fails or ends (the camera may not be live yet).</summary>
    public TimeSpan ReconnectDelay { get; init; } = TimeSpan.FromSeconds(1);

    public bool IsRunning => _running is { IsCompleted: false };

    /// <summary>Raised on a background thread for every processed frame.</summary>
    public event Action<BallTrackPoint>? FrameProcessed;

    /// <summary>Raised on a background thread when the stream connects or drops.</summary>
    public event Action<string>? StatusChanged;

    public void Start()
    {
        if (IsRunning) return;

        _cts = new CancellationTokenSource();
        _startedAt = _time.GetUtcNow();
        var frames = Channel.CreateBounded<Frame>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true, SingleWriter = true },
            dropped => dropped.Image.Dispose());

        var ct = _cts.Token;
        var reader = Task.Run(() => ReadFrames(frames.Writer, ct), ct);
        var processor = Task.Run(() => ProcessFramesAsync(frames.Reader, ct), ct);
        _running = Task.WhenAll(reader, processor);
    }

    public async Task StopAsync()
    {
        if (_cts is null) return;
        await _cts.CancelAsync();
        try
        {
            if (_running is not null) await _running;
        }
        catch (OperationCanceledException) { }
        _cts.Dispose();
        _cts = null;
        _running = null;
        _tracker.Reset();
    }

    private void ReadFrames(ChannelWriter<Frame> writer, CancellationToken ct)
    {
        long index = 0;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                using var capture = new VideoCapture(_streamUrl, VideoCapture.API.Ffmpeg);
                if (!capture.IsOpened)
                {
                    StatusChanged?.Invoke($"Waiting for the stream at {_streamUrl}");
                    ct.WaitHandle.WaitOne(ReconnectDelay);
                    continue;
                }

                StatusChanged?.Invoke("Stream connected");
                while (!ct.IsCancellationRequested)
                {
                    var image = new Mat();
                    if (!capture.Read(image) || image.IsEmpty)
                    {
                        image.Dispose();
                        break;
                    }

                    var frame = new Frame(index++, _time.GetUtcNow(), TimeSpan.FromMilliseconds(capture.Get(CapProp.PosMsec)), image);
                    if (!writer.TryWrite(frame)) frame.Image.Dispose();
                }

                if (!ct.IsCancellationRequested)
                {
                    StatusChanged?.Invoke("Stream dropped, reconnecting");
                    ct.WaitHandle.WaitOne(ReconnectDelay);
                }
            }
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private async Task ProcessFramesAsync(ChannelReader<Frame> reader, CancellationToken ct)
    {
        await foreach (var frame in reader.ReadAllAsync(ct))
        {
            using (frame.Image)
            {
                IReadOnlyList<BallDetection> detections;
                try
                {
                    detections = _detector.Detect(frame.Image);
                }
                catch (Exception e)
                {
                    CrashLog.Write("BallTracking", $"Detector failed on frame {frame.Index}: {e.Message}");
                    continue;
                }

                // Track on the stream's own clock so gaps between frames are measured correctly. Some streams
                // report no position; fall back to when the frame arrived.
                var trackTime = frame.StreamPosition > TimeSpan.Zero ? frame.StreamPosition : frame.ReceivedAt - _startedAt;
                var ball = _tracker.Update(detections, trackTime);
                FrameProcessed?.Invoke(new BallTrackPoint(frame.Index, frame.ReceivedAt, frame.StreamPosition, detections, ball));
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _detector.Dispose();
    }

    private sealed record Frame(long Index, DateTimeOffset ReceivedAt, TimeSpan StreamPosition, Mat Image);
}
