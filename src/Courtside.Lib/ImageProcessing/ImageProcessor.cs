using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using Emgu.CV.Util;

namespace SeniorDesign.ImageProcessing;

public class ImageProcessor : IImageProcessor
{
    private const double MinBallArea = 0.0;
    private const double MinBallPerimeter = 0.0;
    private const double RoundnessSensitivity = 0.0;

    public double GetBallSpeed(VideoCapture capture)
    {
        Utils.ErrorIfNull(capture);

        using BackgroundSubtractorMOG2 backgroundSubtractor = new();
        using Mat frame = new();
        List<System.Drawing.Point> points = [];

        while (capture.Read(frame) && !frame.IsEmpty)
        {
            ProcessFrame(frame, backgroundSubtractor);
            using VectorOfPoint contour = FindCircularContour(frame);
            points.Add(FindContourPosition(contour));
        }

        if (points.Count < 2)
            return 0.0;

        double totalDistance = 0.0;
        for (int i = 0; i < points.Count - 1; i++)
        {
            totalDistance += GetDistance(points[i], points[i + 1]);
        }

        return totalDistance / (points.Count - 1);
    }

    private static void ProcessFrame(Mat frame, BackgroundSubtractorMOG2 backgroundSubtractor)
    {
        Utils.ErrorIfNull(frame);

        CvInvoke.CvtColor(frame, frame, ColorConversion.Bgr2Gray);
        CvInvoke.GaussianBlur(frame, frame, new System.Drawing.Size(3, 3), 4);
        backgroundSubtractor.Apply(frame, frame);
    }

    private VectorOfPoint FindCircularContour(Mat frame)
    {
        Utils.ErrorIfNull(frame);

        VectorOfPoint bestContour = new();
        double bestRoundness = 0.0;

        using VectorOfVectorOfPoint contours = new();
        CvInvoke.FindContours(frame, contours, null, RetrType.External, ChainApproxMethod.ChainApproxSimple);

        for (int i = 0; i < contours.Size; i++)
        {
            VectorOfPoint contour = contours[i];

            double area = CvInvoke.ContourArea(contour);
            if (area < MinBallArea) continue;

            double perimeter = CvInvoke.ArcLength(contour, true);
            if (perimeter < MinBallPerimeter) continue;

            double roundness = (4 * Math.PI * area) / (perimeter * perimeter);
            if (roundness <= RoundnessSensitivity || roundness <= bestRoundness) continue;

            bestContour.Dispose();
            bestContour = new VectorOfPoint(contour.ToArray());
            bestRoundness = roundness;
        }

        return bestContour;
    }

    private static System.Drawing.Point FindContourPosition(VectorOfPoint contour)
    {
        Utils.ErrorIfNull(contour);

        Moments moments = CvInvoke.Moments(contour, true);
        if (moments.M00 == 0)
            return default;

        return new System.Drawing.Point(
            (int)(moments.M10 / moments.M00),
            (int)(moments.M01 / moments.M00));
    }

    private static double GetDistance(System.Drawing.Point p1, System.Drawing.Point p2)
    {
        double dx = p1.X - p2.X;
        double dy = p1.Y - p2.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
