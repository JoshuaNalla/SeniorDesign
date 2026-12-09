namespace Tests;
using SeniorDesign.src.ImageProcessing.Tracking;

// TS-10: Verifies that the ball tracker follows one ball across frames: it starts a track from a detection,
// estimates velocity, bridges missed frames, picks the right candidate, and drops a lost ball.
[Trait("Suite", "TS-10")]
public class TS10_BallTrackerTests
{
    private static readonly TimeSpan FrameTime = TimeSpan.FromSeconds(1.0 / 30);

    // TC-10.1 (Unit): Verify that with no detections there is nothing to track.
    [Fact]
    public void NoDetections_ReturnsNull()
    {
        Assert.Null(new BallTracker().Update([], TimeSpan.Zero));
    }

    // TC-10.2 (Unit): Verify that the first detection starts a track at that position.
    [Fact]
    public void FirstDetection_StartsTrackThere()
    {
        var ball = new BallTracker().Update([new BallDetection(100, 200, 0.9)], TimeSpan.Zero);

        Assert.NotNull(ball);
        Assert.Equal((100.0, 200.0, false), (ball.X, ball.Y, ball.IsPredicted));
    }

    // TC-10.3 (Unit): Verify that a ball moving at a constant 600 px/s is tracked with a velocity within 5%.
    [Fact]
    public void ConstantVelocity_EstimatesVelocity()
    {
        var tracker = new BallTracker();
        TrackedBall? ball = null;
        for (var i = 0; i < 15; i++)
            ball = tracker.Update([At(100 + 600 * Seconds(i), 300)], Time(i));

        Assert.InRange(ball!.VelocityX, 570, 630);
        Assert.InRange(ball.VelocityY, -30, 30);
    }

    // TC-10.4 (Unit): Verify that missed frames are bridged by prediction along the ball's path, and that the
    // track is dropped after more than MaxMissedFrames misses.
    [Fact]
    public void MissedFrames_PredictThenDrop()
    {
        var tracker = new BallTracker(new BallTrackerOptions { MaxMissedFrames = 3 });
        for (var i = 0; i < 10; i++)
            tracker.Update([At(100 + 600 * Seconds(i), 300)], Time(i));

        var predicted = tracker.Update([], Time(10));
        Assert.True(predicted!.IsPredicted);
        Assert.InRange(predicted.X, 100 + 600 * Seconds(10) - 10, 100 + 600 * Seconds(10) + 10);

        tracker.Update([], Time(11));
        Assert.NotNull(tracker.Update([], Time(12)));
        Assert.Null(tracker.Update([], Time(13)));
        Assert.False(tracker.HasTrack);
    }

    // TC-10.5 (Unit): Verify that the tracker keeps following the detection near the ball's predicted position
    // even when a more confident detection appears elsewhere in the frame.
    [Fact]
    public void PrefersDetectionNearPrediction()
    {
        var tracker = new BallTracker();
        for (var i = 0; i < 5; i++)
            tracker.Update([At(100 + 10 * i, 300)], Time(i));

        var ball = tracker.Update([new BallDetection(1500, 900, 0.99), new BallDetection(150, 300, 0.5)], Time(5));

        Assert.InRange(ball!.X, 140, 160);
        Assert.False(ball.IsPredicted);
    }

    // TC-10.6 (Unit): Verify that detections below the confidence threshold are ignored.
    [Fact]
    public void LowConfidence_Ignored()
    {
        var tracker = new BallTracker(new BallTrackerOptions { MinConfidence = 0.5 });
        Assert.Null(tracker.Update([new BallDetection(100, 100, 0.2)], TimeSpan.Zero));
    }

    // TC-10.7 (Unit): Verify that the tracker smooths detector jitter: its position error is smaller than the
    // error of the raw detections.
    [Fact]
    public void NoisyDetections_AreSmoothed()
    {
        var tracker = new BallTracker();
        double rawError = 0, trackedError = 0;
        for (var i = 0; i < 60; i++)
        {
            var trueX = 100 + 600 * Seconds(i);
            var noise = (i % 2 == 0 ? 3 : -3) * (i % 3 == 0 ? 1.5 : 1);
            var ball = tracker.Update([At(trueX + noise, 300)], Time(i));
            if (i < 10) continue; // let the filter settle
            rawError += noise * noise;
            trackedError += (ball!.X - trueX) * (ball.X - trueX);
        }

        Assert.True(trackedError < rawError, $"tracked {trackedError:0.0} vs raw {rawError:0.0}");
    }

    private static BallDetection At(double x, double y) => new(x, y, 0.9);
    private static TimeSpan Time(int frame) => FrameTime * frame;
    private static double Seconds(int frame) => Time(frame).TotalSeconds;
}
