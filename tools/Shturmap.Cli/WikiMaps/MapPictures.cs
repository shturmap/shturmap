using System.Runtime.InteropServices;
using OpenCvSharp;
using OpenCvSharp.Features2D;

namespace Shturmap.Cli.WikiMaps;

/// <summary>A picture registered onto a base: the similarity picture pixel → base pixel (2×3, row major), its RANSAC
/// inliers and ratio-test matches, and the inliers' RMS error in base pixels.</summary>
internal sealed record Registration(double[] A, int Inliers, int Good, double RmsPx)
{
    public bool Registered => Inliers >= MapPictures.MinInliers;

    public (double X, double Y) Apply(double x, double y) => (A[0] * x + A[1] * y + A[2], A[3] * x + A[4] * y + A[5]);
}

/// <summary>A red ring, box or outline found on a picture: its centre in picture pixels, in base pixels, its frame
/// and the area it encloses.</summary>
internal sealed record Mark(double Px, double Py, double BaseX, double BaseY, Rect Box, int Enclosed);

/// <summary>A picture's features for matching: RootSIFT descriptors and their keypoints' positions.</summary>
internal sealed class Features(Point2f[] points, Mat descriptors) : IDisposable
{
    public Point2f[] Points { get; } = points;
    public Mat Descriptors { get; } = descriptors;
    public void Dispose() => Descriptors.Dispose();
}

/// <summary>
/// The study's picture method (wiki-mapcrops register.py, markers.py, stage2.py), ported as measured: RootSIFT
/// features, ratio-test matches and a RANSAC similarity onto the map's base; red rings, boxes and outlines found as
/// holes in the red that is left once the map art's own red is taken away (red in at least <see cref="ArtShare"/> of
/// the map's registered pictures, and red in the base itself). Pixel thresholds are the study's, for pictures
/// <see cref="Width"/> px wide.
/// </summary>
internal static class MapPictures
{
    /// <summary>The width the check run asks the wiki's pictures and bases at (owner, 2026-12-18).</summary>
    public const int Width = 1600;

    public const int SiftFeatures = 40000, MinInliers = 100, MinGood = 6, RansacIterations = 20000;
    public const double Ratio = 0.75, RansacPx = 4.0, RansacConfidence = 0.999;

    public const double ArtShare = 0.4;
    public const int ArtMinPictures = 3;

    /// <summary>A hole is a mark from this enclosed area (px at <see cref="Width"/>).</summary>
    public const int MinEnclosed = 16;

    /// <summary>Hole diameter over stroke width: drawn rings are thinner than letter strokes.</summary>
    public const double MinHoleToStroke = 1.2;

    /// <summary>A hole whose stroke is at least this share of its neighbours' is a letter.</summary>
    public const double TextStrokeShare = 0.7;

    public const double MaxInnerRed = 0.3;

    public static Mat Decode(byte[] bytes)
    {
        var image = Cv2.ImDecode(bytes, ImreadModes.Color);
        if (image.Empty())
            throw new InvalidDataException("not a picture OpenCV reads");
        return image;
    }

    /// <summary>RootSIFT: SIFT descriptors L1-normalised, then square-rooted.</summary>
    public static Features Describe(Mat bgr)
    {
        using var gray = new Mat();
        Cv2.CvtColor(bgr, gray, ColorConversionCodes.BGR2GRAY);
        using var sift = SIFT.Create(SiftFeatures);
        var descriptors = new Mat();
        sift.DetectAndCompute(gray, null, out var keypoints, descriptors);
        if (keypoints.Length > 0)
        {
            var (rows, cols) = (descriptors.Rows, descriptors.Cols);
            var data = new float[rows * cols];
            Marshal.Copy(descriptors.Data, data, 0, data.Length);
            for (var r = 0; r < rows; r++)
            {
                var sum = 0.0;
                for (var c = 0; c < cols; c++)
                    sum += data[r * cols + c];
                for (var c = 0; c < cols; c++)
                    data[r * cols + c] = (float)Math.Sqrt(data[r * cols + c] / (sum + 1e-7));
            }
            Marshal.Copy(data, 0, descriptors.Data, data.Length);
        }
        return new Features([.. keypoints.Select(k => k.Pt)], descriptors);
    }

    /// <summary>The picture registered onto a base, or null without enough matches to try.</summary>
    public static Registration? Register(Features picture, Features baseFeatures)
    {
        if (picture.Points.Length < 10 || baseFeatures.Points.Length < 2)
            return null;
        using var matcher = new BFMatcher(NormTypes.L2);
        var good = matcher.KnnMatch(picture.Descriptors, baseFeatures.Descriptors, 2)
            .Where(m => m.Length == 2 && m[0].Distance < Ratio * m[1].Distance).Select(m => m[0]).ToList();
        if (good.Count < MinGood)
            return null;
        var src = good.Select(g => picture.Points[g.QueryIdx]).ToArray();
        var dst = good.Select(g => baseFeatures.Points[g.TrainIdx]).ToArray();
        using var inliers = new Mat();
        using var a = Cv2.EstimateAffinePartial2D(InputArray.Create(src), InputArray.Create(dst), inliers,
            RobustEstimationAlgorithms.RANSAC, RansacPx, RansacIterations, RansacConfidence);
        if (a is null || a.Empty())
            return new Registration([1, 0, 0, 0, 1, 0], 0, good.Count, 0);
        var m = new double[6];
        for (var i = 0; i < 6; i++)
            m[i] = a.At<double>(i / 3, i % 3);
        var flags = new byte[inliers.Rows];
        Marshal.Copy(inliers.Data, flags, 0, flags.Length);
        var registration = new Registration(m, 0, good.Count, 0);
        var errors = new List<double>();
        for (var i = 0; i < flags.Length; i++)
            if (flags[i] != 0)
            {
                var (x, y) = registration.Apply(src[i].X, src[i].Y);
                errors.Add((x - dst[i].X) * (x - dst[i].X) + (y - dst[i].Y) * (y - dst[i].Y));
            }
        return registration with { Inliers = errors.Count, RmsPx = errors.Count > 0 ? Math.Sqrt(errors.Average()) : 0 };
    }

    /// <summary>Red pixels (HSV hue at most 8 or at least 172, saturation 150, value 140 and up), 1 where red.</summary>
    public static Mat RedMask(Mat bgr)
    {
        using var hsv = new Mat();
        Cv2.CvtColor(bgr, hsv, ColorConversionCodes.BGR2HSV);
        using var low = new Mat();
        using var high = new Mat();
        Cv2.InRange(hsv, new Scalar(0, 150, 140), new Scalar(8, 255, 255), low);
        Cv2.InRange(hsv, new Scalar(172, 150, 140), new Scalar(180, 255, 255), high);
        var red = new Mat();
        Cv2.BitwiseOr(low, high, red);
        Cv2.Threshold(red, red, 0, 1, ThresholdTypes.Binary);
        return red;
    }

    public static Mat Matrix(Registration r)
    {
        var m = new Mat(3, 3, MatType.CV_64FC1, Scalar.All(0));
        for (var i = 0; i < 6; i++)
            m.Set(i / 3, i % 3, r.A[i]);
        m.Set(2, 2, 1.0);
        return m;
    }

    /// <summary>The red of the map's own art, gathered over the map's registered pictures in the base's frame: per
    /// pixel the red (dilated 5×5) and the pictures covering it.</summary>
    public sealed class Consensus(Size baseSize) : IDisposable
    {
        private readonly Mat _red = new(baseSize, MatType.CV_32FC1, Scalar.All(0));
        private readonly Mat _count = new(baseSize, MatType.CV_32FC1, Scalar.All(0));

        public void Add(Mat picture, Registration r)
        {
            using var m = Matrix(r);
            using var red = RedMask(picture);
            using var warped = new Mat();
            Cv2.WarpPerspective(red, warped, m, baseSize, InterpolationFlags.Nearest);
            using var kernel = Mat.Ones(5, 5, MatType.CV_8UC1).ToMat();
            Cv2.Dilate(warped, warped, kernel);
            using var ones = new Mat(picture.Size(), MatType.CV_8UC1, Scalar.All(1));
            using var cover = new Mat();
            Cv2.WarpPerspective(ones, cover, m, baseSize, InterpolationFlags.Nearest);
            using var redF = new Mat();
            using var coverF = new Mat();
            warped.ConvertTo(redF, MatType.CV_32FC1);
            cover.ConvertTo(coverF, MatType.CV_32FC1);
            Cv2.Add(_red, redF, _red);
            Cv2.Add(_count, coverF, _count);
        }

        /// <summary>1 where at least <see cref="ArtShare"/> of at least <see cref="ArtMinPictures"/> covering pictures are red.</summary>
        public Mat Art()
        {
            var art = new Mat(baseSize, MatType.CV_8UC1, Scalar.All(0));
            var red = Floats(_red);
            var count = Floats(_count);
            var bytes = new byte[red.Length];
            for (var i = 0; i < red.Length; i++)
                bytes[i] = count[i] >= ArtMinPictures && red[i] / Math.Max(count[i], 1) >= ArtShare ? (byte)1 : (byte)0;
            Marshal.Copy(bytes, 0, art.Data, bytes.Length);
            return art;
        }

        public void Dispose()
        {
            _red.Dispose();
            _count.Dispose();
        }
    }

    /// <summary>The picture's marks: its red without the art's (the consensus, and the base's own red dilated 7×7),
    /// both taken into the picture's frame.</summary>
    public static List<Mark> Marks(Mat picture, Registration r, Mat artInBase, Mat baseRed)
    {
        using var m = Matrix(r);
        using var inverse = m.Inv();
        using var art = new Mat();
        Cv2.WarpPerspective(artInBase, art, inverse, picture.Size(), InterpolationFlags.Nearest);
        using var baseArt = new Mat();
        Cv2.WarpPerspective(baseRed, baseArt, inverse, picture.Size(), InterpolationFlags.Nearest);
        Cv2.BitwiseOr(art, baseArt, art);
        using var red = RedMask(picture);
        using var notArt = new Mat();
        Cv2.Subtract(Scalar.All(1), art, notArt);
        Cv2.BitwiseAnd(red, notArt, red);
        return Holes(red, r);
    }

    /// <summary>The base's own red, dilated 7×7.</summary>
    public static Mat BaseRed(Mat baseImage)
    {
        var red = RedMask(baseImage);
        using var kernel = Mat.Ones(7, 7, MatType.CV_8UC1).ToMat();
        Cv2.Dilate(red, red, kernel);
        return red;
    }

    private static float[] Floats(Mat m)
    {
        using var c = m.IsContinuous() ? m.Clone() : m.Clone();
        var data = new float[c.Rows * c.Cols];
        Marshal.Copy(c.Data, data, 0, data.Length);
        return data;
    }

    private static byte[] Bytes(Mat m)
    {
        using var c = m.Clone();
        var data = new byte[c.Rows * c.Cols];
        Marshal.Copy(c.Data, data, 0, data.Length);
        return data;
    }

    private sealed record Component(int X, int Y, int W, int H, double Cx, double Cy, double Stroke);

    /// <summary>
    /// Holes in the red (inner contours) that are marks: at least <see cref="MinEnclosed"/> px, nearly free of red
    /// inside, at least <see cref="MinHoleToStroke"/> times as wide as the red stroke around them, and not a letter
    /// of a caption. A frame drawn twice gives nested holes: the outermost is kept.
    /// </summary>
    public static List<Mark> Holes(Mat redMask, Registration r)
    {
        using var red = new Mat();
        using (var k3 = Mat.Ones(3, 3, MatType.CV_8UC1).ToMat())
            Cv2.MorphologyEx(redMask, red, MorphTypes.Close, k3);
        var (w, h) = (red.Cols, red.Rows);
        var redBytes = Bytes(red);
        Cv2.FindContours(red, out var contours, out var hierarchy, RetrievalModes.CComp, ContourApproximationModes.ApproxNone);
        using var distMat = new Mat();
        Cv2.DistanceTransform(red, distMat, DistanceTypes.L2, DistanceTransformMasks.Mask3);
        var dist = Floats(distMat);
        using var labels = new Mat();
        using var stats = new Mat();
        using var centroids = new Mat();
        var n = Cv2.ConnectedComponentsWithStats(red, labels, stats, centroids, PixelConnectivity.Connectivity8);
        var lab = new int[w * h];
        Marshal.Copy(labels.Data, lab, 0, lab.Length);
        var comps = new List<Component>();
        for (var i = 1; i < n; i++)
        {
            if (stats.At<int>(i, (int)ConnectedComponentsTypes.Area) < 3)
                continue;
            var (x, y, cw, ch) = (stats.At<int>(i, 0), stats.At<int>(i, 1), stats.At<int>(i, 2), stats.At<int>(i, 3));
            var values = new List<double>();
            for (var yy = y; yy < y + ch; yy++)
                for (var xx = x; xx < x + cw; xx++)
                    if (lab[yy * w + xx] == i)
                        values.Add(dist[yy * w + xx]);
            comps.Add(new Component(x, y, cw, ch, centroids.At<double>(i, 0), centroids.At<double>(i, 1), 2.0 * MapCalibrator.Percentile(values, 75)));
        }
        var found = new List<Mark>();
        for (var i = 0; i < contours.Length; i++)
        {
            if (hierarchy[i].Parent < 0)
                continue; // outer contours are strokes; inner contours enclose holes
            var box = Cv2.BoundingRect(contours[i]);
            // The filled contour, in its box grown by 3 px so the 5×5 erosion sees what the whole picture holds.
            var roi = Grow(box, 3, w, h);
            using var filled = new Mat(roi.Size, MatType.CV_8UC1, Scalar.All(0));
            Cv2.DrawContours(filled, contours, i, Scalar.All(1), -1, offset: new Point(-roi.X, -roi.Y));
            var filledBytes = Bytes(filled);
            var hole = new bool[filledBytes.Length];
            var area = 0;
            long sumX = 0, sumY = 0;
            for (var yy = 0; yy < roi.Height; yy++)
                for (var xx = 0; xx < roi.Width; xx++)
                {
                    var at = yy * roi.Width + xx;
                    if (filledBytes[at] != 0 && redBytes[(yy + roi.Y) * w + xx + roi.X] == 0)
                    {
                        hole[at] = true;
                        area++;
                        sumX += xx + roi.X;
                        sumY += yy + roi.Y;
                    }
                }
            if (area < MinEnclosed)
                continue;
            var radius = Math.Sqrt(area / Math.PI);
            var k = (int)Math.Round(0.6 * radius + 3);
            // The band around the hole: the hole dilated by an ellipse of 2k+1, less the hole.
            var outer = Grow(box, k + 1, w, h);
            using var holeMat = new Mat(outer.Size, MatType.CV_8UC1, Scalar.All(0));
            var holeOuter = new byte[outer.Width * outer.Height];
            for (var yy = 0; yy < roi.Height; yy++)
                for (var xx = 0; xx < roi.Width; xx++)
                    if (hole[yy * roi.Width + xx])
                    {
                        var (gx, gy) = (xx + roi.X - outer.X, yy + roi.Y - outer.Y);
                        if (gx >= 0 && gy >= 0 && gx < outer.Width && gy < outer.Height)
                            holeOuter[gy * outer.Width + gx] = 1;
                    }
            Marshal.Copy(holeOuter, 0, holeMat.Data, holeOuter.Length);
            using var dilated = new Mat();
            using (var ellipse = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(2 * k + 1, 2 * k + 1)))
                Cv2.Dilate(holeMat, dilated, ellipse);
            var band = Bytes(dilated);
            var strokes = new List<double>();
            for (var yy = 0; yy < outer.Height; yy++)
                for (var xx = 0; xx < outer.Width; xx++)
                {
                    var at = yy * outer.Width + xx;
                    var g = (yy + outer.Y) * w + xx + outer.X;
                    if (band[at] != 0 && holeOuter[at] == 0 && redBytes[g] != 0)
                        strokes.Add(dist[g]);
                }
            using var core = new Mat();
            using (var k5 = Mat.Ones(5, 5, MatType.CV_8UC1).ToMat())
                Cv2.Erode(filled, core, k5);
            var coreBytes = Bytes(core);
            int coreCount = 0, coreRed = 0;
            for (var yy = 0; yy < roi.Height; yy++)
                for (var xx = 0; xx < roi.Width; xx++)
                    if (coreBytes[yy * roi.Width + xx] != 0)
                    {
                        coreCount++;
                        if (redBytes[(yy + roi.Y) * w + xx + roi.X] != 0)
                            coreRed++;
                    }
            var innerRed = coreCount > 0 ? (double)coreRed / coreCount : 0.0;
            var stroke = strokes.Count > 0 ? 2.0 * MapCalibrator.Percentile(strokes, 75) : 99.0;
            var ratio = 2.0 * radius / Math.Max(stroke, 1.0);
            if (ratio < MinHoleToStroke || innerRed > MaxInnerRed || InTextLine(box, comps, stroke))
                continue;
            var (cx, cy) = ((double)sumX / area, (double)sumY / area);
            var (bx, by) = r.Apply(cx, cy);
            found.Add(new Mark(cx, cy, bx, by, box, area));
        }
        var keep = new List<Mark>();
        foreach (var f in found.OrderByDescending(f => f.Enclosed))
            if (!keep.Any(k => k.Box.X <= f.Px && f.Px <= k.Box.X + k.Box.Width && k.Box.Y <= f.Py && f.Py <= k.Box.Y + k.Box.Height))
                keep.Add(f);
        return keep;
    }

    private static Rect Grow(Rect r, int by, int w, int h)
    {
        var (x0, y0) = (Math.Max(0, r.X - by), Math.Max(0, r.Y - by));
        var (x1, y1) = (Math.Min(w, r.X + r.Width + by), Math.Min(h, r.Y + r.Height + by));
        return new Rect(x0, y0, x1 - x0, y1 - y0);
    }

    // A hole is a letter when its glyph has two or more glyph-sized neighbours on one line drawn with about the same
    // stroke; a drawn ring beside its caption has a much thinner stroke.
    private static bool InTextLine(Rect hole, List<Component> comps, double ownStroke)
    {
        var (cx, cy) = (hole.X + hole.Width / 2.0, hole.Y + hole.Height / 2.0);
        var own = comps.Where(c => c.X <= cx && cx <= c.X + c.W && c.Y <= cy && cy <= c.Y + c.H).ToList();
        if (own.Count == 0)
            return false;
        var glyph = own.MinBy(c => (long)c.W * c.H)!;
        double gh = glyph.H;
        var strokes = comps.Where(c => !ReferenceEquals(c, glyph) && 0.5 * gh <= c.H && c.H <= 2 * gh
            && Math.Abs(c.Cy - (glyph.Y + gh / 2)) <= 0.4 * gh && Math.Abs(c.Cx - (glyph.X + glyph.W / 2.0)) <= 3 * gh)
            .Select(c => c.Stroke).ToList();
        var run = glyph.W > 2.5 * gh; // the glyph is already a run of joined letters
        if (run)
            strokes.Add(glyph.Stroke);
        return strokes.Count >= 2 && ownStroke >= TextStrokeShare * MapCalibrator.Percentile(strokes, 50)
            || run && ownStroke >= TextStrokeShare * glyph.Stroke && strokes.Count >= 1;
    }

    /// <summary>A crop of the picture around a mark, as PNG.</summary>
    public static byte[] Crop(Mat picture, double px, double py, int half = 64)
    {
        var x0 = Math.Clamp((int)px - half, 0, Math.Max(0, picture.Cols - 1));
        var y0 = Math.Clamp((int)py - half, 0, Math.Max(0, picture.Rows - 1));
        var x1 = Math.Clamp((int)px + half, x0 + 1, picture.Cols);
        var y1 = Math.Clamp((int)py + half, y0 + 1, picture.Rows);
        using var crop = new Mat(picture, new Rect(x0, y0, x1 - x0, y1 - y0));
        Cv2.ImEncode(".png", crop, out var png);
        return png;
    }
}
