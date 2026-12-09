using Emgu.CV;

namespace SeniorDesign.src.ImageProcessing.Tracking;

/// <summary>One possible ball in one frame, in pixel coordinates.</summary>
public sealed record BallDetection(double X, double Y, double Confidence, double Radius = 0);

/// <summary>
/// Finds tennis balls in a single frame. The model goes behind this interface: for example a YOLO or
/// TrackNet network exported to ONNX and run with Emgu's DNN module or ONNX Runtime.
/// Detectors that need several frames (TrackNet looks at three) can keep their own frame history.
/// </summary>
public interface IBallDetector : IDisposable
{
    /// <summary>All candidate balls in the frame, in any order. Empty if there are none.</summary>
    IReadOnlyList<BallDetection> Detect(Mat frame);
}
