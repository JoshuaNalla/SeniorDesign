namespace SeniorDesign.src.ImageProcessing.Tracking;

/// <summary>The tracker's estimate of the ball at one moment. Units are pixels and pixels per second.</summary>
public sealed record TrackedBall(
    double X,
    double Y,
    double VelocityX,
    double VelocityY,
    TimeSpan Timestamp,
    bool IsPredicted,   // true when no detection matched this frame and the position is extrapolated
    int MissedFrames);

public sealed record BallTrackerOptions
{
    /// <summary>Detections below this confidence are ignored.</summary>
    public double MinConfidence { get; init; } = 0.3;

    /// <summary>
    /// A detection must be within this many pixels of the predicted position to count as the same ball.
    /// About one frame of a fast shot at 1080p and 30 fps.
    /// </summary>
    public double GateRadiusPx { get; init; } = 150;

    /// <summary>Frames the ball can go undetected (blur, occlusion, out of frame) before the track is dropped.</summary>
    public int MaxMissedFrames { get; init; } = 5;

    /// <summary>Standard deviation of the ball's acceleration, px/s². Higher follows bounces and hits faster.</summary>
    public double AccelerationStdPx { get; init; } = 3000;

    /// <summary>Standard deviation of the detector's position error, px.</summary>
    public double MeasurementStdPx { get; init; } = 3;
}

/// <summary>
/// Follows one ball across frames with a constant-velocity Kalman filter. It smooths detector noise,
/// bridges frames where the ball is missed, and picks the right candidate when the detector returns several.
/// x and y are filtered independently, which is exact here because their noise is independent.
/// </summary>
public sealed class BallTracker
{
    private readonly BallTrackerOptions _options;
    private Axis _x;
    private Axis _y;
    private TimeSpan _lastTimestamp;
    private int _missed;
    private bool _hasTrack;

    public BallTracker(BallTrackerOptions? options = null) => _options = options ?? new BallTrackerOptions();

    public bool HasTrack => _hasTrack;

    /// <summary>
    /// Feeds one frame's detections. Returns the current estimate, or null if there is no ball to follow.
    /// Timestamps must not go backwards.
    /// </summary>
    public TrackedBall? Update(IReadOnlyList<BallDetection> detections, TimeSpan timestamp)
    {
        var candidates = detections.Where(d => d.Confidence >= _options.MinConfidence).ToList();

        if (!_hasTrack)
        {
            if (candidates.Count == 0) return null;
            var best = candidates.MaxBy(d => d.Confidence)!;
            Start(best, timestamp);
            return Estimate(timestamp, isPredicted: false);
        }

        var dt = Math.Max(0, (timestamp - _lastTimestamp).TotalSeconds);
        _lastTimestamp = timestamp;
        var q = _options.AccelerationStdPx * _options.AccelerationStdPx;
        _x.Predict(dt, q);
        _y.Predict(dt, q);

        var match = candidates
            .Select(d => (Detection: d, Distance: Math.Sqrt(Square(d.X - _x.Position) + Square(d.Y - _y.Position))))
            .Where(c => c.Distance <= _options.GateRadiusPx)
            .OrderBy(c => c.Distance)
            .Select(c => c.Detection)
            .FirstOrDefault();

        if (match is not null)
        {
            var r = Square(_options.MeasurementStdPx);
            _x.Correct(match.X, r);
            _y.Correct(match.Y, r);
            _missed = 0;
            return Estimate(timestamp, isPredicted: false);
        }

        _missed++;
        if (_missed <= _options.MaxMissedFrames)
            return Estimate(timestamp, isPredicted: true);

        // Lost it. Start over from the best detection this frame, if there is one.
        _hasTrack = false;
        if (candidates.Count == 0) return null;
        Start(candidates.MaxBy(d => d.Confidence)!, timestamp);
        return Estimate(timestamp, isPredicted: false);
    }

    public void Reset() => _hasTrack = false;

    private void Start(BallDetection d, TimeSpan timestamp)
    {
        var r = Square(_options.MeasurementStdPx);
        // Unknown starting velocity: a large variance lets the first few detections set it.
        const double initialVelocityVariance = 1e7;
        _x = new Axis(d.X, r, initialVelocityVariance);
        _y = new Axis(d.Y, r, initialVelocityVariance);
        _lastTimestamp = timestamp;
        _missed = 0;
        _hasTrack = true;
    }

    private TrackedBall Estimate(TimeSpan timestamp, bool isPredicted) =>
        new(_x.Position, _y.Position, _x.Velocity, _y.Velocity, timestamp, isPredicted, _missed);

    private static double Square(double v) => v * v;

    /// <summary>One axis of the filter: state [position, velocity] and its 2x2 covariance.</summary>
    private struct Axis
    {
        public double Position;
        public double Velocity;
        private double _p00, _p01, _p10, _p11;

        public Axis(double position, double positionVariance, double velocityVariance)
        {
            Position = position;
            Velocity = 0;
            _p00 = positionVariance;
            _p01 = _p10 = 0;
            _p11 = velocityVariance;
        }

        /// <summary>x = F x, P = F P Fᵀ + Q, with F = [[1, dt], [0, 1]] and white-noise acceleration Q.</summary>
        public void Predict(double dt, double accelerationVariance)
        {
            Position += Velocity * dt;

            var p00 = _p00 + dt * (_p10 + _p01) + dt * dt * _p11;
            var p01 = _p01 + dt * _p11;
            var p10 = _p10 + dt * _p11;
            var p11 = _p11;

            var dt2 = dt * dt;
            _p00 = p00 + accelerationVariance * dt2 * dt2 / 4;
            _p01 = p01 + accelerationVariance * dt2 * dt / 2;
            _p10 = p10 + accelerationVariance * dt2 * dt / 2;
            _p11 = p11 + accelerationVariance * dt2;
        }

        /// <summary>Standard Kalman update for a position measurement, H = [1, 0].</summary>
        public void Correct(double measured, double measurementVariance)
        {
            var s = _p00 + measurementVariance;
            var k0 = _p00 / s;
            var k1 = _p10 / s;
            var innovation = measured - Position;

            Position += k0 * innovation;
            Velocity += k1 * innovation;

            var p00 = (1 - k0) * _p00;
            var p01 = (1 - k0) * _p01;
            var p10 = _p10 - k1 * _p00;
            var p11 = _p11 - k1 * _p01;
            (_p00, _p01, _p10, _p11) = (p00, p01, p10, p11);
        }
    }
}
