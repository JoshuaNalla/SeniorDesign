// NOT IMPLEMENTED TO TEST, WE OUGHTA GET THIS DONE SOON.
// TC-6.1 and TC-6.2 are commented out until BallSpeedMath is switched on.

namespace Tests;
using System.Drawing;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using SeniorDesign.ImageProcessing;

// TS-6: Verifies that the app detects the ball in video frames and calculates its speed from how far it
// moves between frames.
// TC-6.1 and 6.2 are pure math and run anywhere (commented out below until BallSpeedMath is switched on).
// TC-6.3 and 6.4 need the EmguCV native runtime, which the project only ships for Windows,
// so they are skipped on macOS. Run them on Windows with: dotnet test --filter Suite=TS-6

/// <summary>A [Fact] that only runs on Windows, where the EmguCV (OpenCV) native runtime is available.</summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
            Skip = "Needs the EmguCV native runtime, which the project only ships for Windows.";
    }
}

[Trait("Suite", "TS-6")]
public class TS6_BallSpeedTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("courtside-ts6-").FullName;
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static List<Point> Line(int count, int dx, int dy, int x0 = 0, int y0 = 0)
        => Enumerable.Range(0, count).Select(i => new Point(x0 + i * dx, y0 + i * dy)).ToList();

    // Writes a black 320x240 video with a white ball (radius 8) moving ballStepPx pixels right each frame.
    private string MakeVideo(int frames, int ballStepPx)
    {
        var path = System.IO.Path.Combine(_dir, $"ball_{Guid.NewGuid():N}.avi");
        using var writer = new VideoWriter(path, VideoWriter.Fourcc('M', 'J', 'P', 'G'), 30, new Size(320, 240), true);
        for (int i = 0; i < frames; i++)
        {
            using var frame = new Mat(240, 320, DepthType.Cv8U, 3);
            frame.SetTo(new MCvScalar(0, 0, 0));
            CvInvoke.Circle(frame, new Point(20 + i * ballStepPx, 120), 8, new MCvScalar(255, 255, 255), -1);
            writer.Write(frame);
        }
        return path;
    }

    private static double SpeedOf(string videoPath)
    {
        using var capture = new VideoCapture(videoPath);
        return new ImageProcessor().GetBallSpeed(capture);
    }

    // TC-6.1 and TC-6.2 are commented out until src/SeniorDesign/ImageProcessing/BallSpeedMath.cs is switched on.
//    // TC-6.1 (Unit): Verify that a ball moving 10 pixels per frame in a straight line has a calculated speed
//    // of 10 pixels per frame. (SF-10.2)
//    [Fact]
//    public void AverageSpeed_ConstantHorizontalMotion()
//    {
//        Assert.Equal(10.0, BallSpeedMath.AverageSpeed(Line(30, dx: 10, dy: 0)), precision: 9);
//    }

//    // TC-6.2 (Unit): Verify that a ball that doesn't move has a calculated speed of 0. (SF-10.2)
//    [Fact]
//    public void AverageSpeed_StationaryBall_IsZero()
//    {
//        Assert.Equal(0.0, BallSpeedMath.AverageSpeed(Line(10, dx: 0, dy: 0, x0: 50, y0: 50)));
//    }

    // TC-6.3 (Integration): Verify that processing the same video twice gives the same speed. (SF-10.2)
    [WindowsFact]
    public void Video_SameVideoTwice_SameSpeed()
    {
        var path = MakeVideo(frames: 25, ballStepPx: 10);
        Assert.Equal(SpeedOf(path), SpeedOf(path), precision: 9);
    }

    // TC-6.4 (Integration): Verify that in a video of a ball moving 10 pixels per frame, the system detects
    // the ball and measures a speed within 10% of 10 pixels per frame. (SF-10.1, SF-10.2)
    [WindowsFact]
    public void Video_MovingBall_SpeedWithinTenPercent()
    {
        Assert.InRange(SpeedOf(MakeVideo(frames: 25, ballStepPx: 10)), 9.0, 11.0);
    }
}
