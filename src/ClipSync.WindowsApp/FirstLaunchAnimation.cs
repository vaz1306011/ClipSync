using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace ClipSync.WindowsApp;

internal sealed class FirstLaunchAnimation(Brush background, FrameworkElement titleIcon)
    : FrameworkElement
{
    private const int SamplesPerSection = 160;
    private const double BadgeSize = 144;
    private const double ExpandedSize = BadgeSize * 1.45;
    private const double EntrySeconds = 0.45;
    private const double DrawSeconds = EntrySeconds + 0.84;
    private const double CollapseSeconds = 0.64;
    private const double FlightStart = DrawSeconds + CollapseSeconds + 1.0;
    private const double FlightSeconds = 0.82;

    // The tile, rotation and paperclip outline match Assets/ClipSync.svg.
    private static readonly Brush Tile = MakeBrush("#DBF484");
    private static readonly Pen Ink = MakeInk();
    private static readonly Rect IconBounds = new(0, 0, 256, 256);
    private static readonly PathGeometry Logo = MakePath(
        "M71 111V151A56 56 0 0 0 183 151V93A39 39 0 0 0 105 93V151A23 23 0 0 0 151 151V88",
        new RotateTransform(37, 128, 128));
    private static readonly Point[] LogoPoints = Sample(Logo);

    private readonly Stopwatch _clock = new();
    private Point[]? _threadPoints;

    internal event Action? Completed;

    internal void Start()
    {
        _clock.Start();
        CompositionTarget.Rendering += RenderFrame;
    }

    internal void Stop()
    {
        CompositionTarget.Rendering -= RenderFrame;
        _clock.Stop();
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        if (_clock.Elapsed.TotalSeconds >= FlightStart + FlightSeconds)
            Completed?.Invoke();
        else
            InvalidateVisual();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        _threadPoints = null;
    }

    protected override void OnRender(DrawingContext drawing)
    {
        double seconds = _clock.Elapsed.TotalSeconds;
        double flight = Math.Clamp((seconds - FlightStart) / FlightSeconds, 0, 1);
        var center = new Point(ActualWidth / 2, ActualHeight / 2);

        drawing.PushOpacity(Math.Pow(1 - flight, 3));
        drawing.DrawRectangle(background, null, new Rect(RenderSize));
        drawing.Pop();

        if (seconds < FlightStart)
            DrawCenterStage(drawing, seconds, center);
        else
            DrawFlight(drawing, flight, center);
    }

    private void DrawCenterStage(DrawingContext drawing, double seconds, Point center)
    {
        double collapse = Math.Clamp((seconds - DrawSeconds) / CollapseSeconds, 0, 1);
        double remaining = Math.Pow(1 - collapse, 3);
        double recoil = Math.Sin(Math.PI * collapse);
        double size = BadgeSize + (ExpandedSize - BadgeSize) * remaining - BadgeSize * 0.10 * recoil * recoil;
        double width = size + (ActualWidth - size) * remaining;
        double height = size + (ActualHeight - size) * remaining;
        double radius = size * 58 / 256 * (1 - remaining);
        drawing.DrawRoundedRectangle(Tile, null,
            new Rect(center.X - width / 2, center.Y - height / 2, width, height), radius, radius);

        PushLogoTransform(drawing, center, size, angle: 0);

        double entryTime = Math.Clamp(seconds / EntrySeconds, 0, 1);
        double entry = Math.Pow(entryTime, 2.25) * (2.65 - 1.65 * entryTime);
        double wrap = Math.Clamp((seconds - EntrySeconds) / (DrawSeconds - EntrySeconds), 0, 1);
        if (wrap >= 1)
        {
            drawing.DrawGeometry(null, Ink, Logo);
        }
        else if (entry > 0)
        {
            var points = _threadPoints ??= MakeThreadPoints(RenderSize);
            // As the head winds the logo, the tail travels along the lead-in toward the join.
            DrawThread(drawing, points, wrap * SamplesPerSection, (entry + wrap) * SamplesPerSection);
        }

        drawing.Pop();
    }

    private void DrawFlight(DrawingContext drawing, double flight, Point center)
    {
        double travel = SmoothStep(Math.Clamp((flight - 0.12) / 0.88, 0, 1));
        Point target = titleIcon.TranslatePoint(new Point(titleIcon.ActualWidth / 2, titleIcon.ActualHeight / 2), this);
        double targetSize = Math.Min(titleIcon.ActualWidth, titleIcon.ActualHeight);
        double size = BadgeSize + (targetSize - BadgeSize) * travel;
        size += BadgeSize * 0.13 * Math.Sin(Math.PI * Math.Min(flight / 0.3, 1));
        var position = new Point(
            center.X + (target.X - center.X) * travel,
            center.Y + (target.Y - center.Y) * travel + 30 * Math.Sin(Math.PI * travel));

        PushLogoTransform(drawing, position, size, -360 * SmoothStep(flight));
        drawing.DrawRoundedRectangle(Tile, null, IconBounds, 58, 58);
        drawing.DrawGeometry(null, Ink, Logo);
        drawing.Pop();
    }

    private static void PushLogoTransform(DrawingContext drawing, Point position, double size, double angle)
    {
        var transform = new Matrix();
        transform.Translate(-128, -128);
        transform.Scale(size / 256, size / 256);
        transform.Rotate(angle);
        transform.Translate(position.X, position.Y);
        drawing.PushTransform(new MatrixTransform(transform));
    }

    private static Point[] MakeThreadPoints(Size viewport)
    {
        double scale = ExpandedSize / 256;
        double startY = 128 - (viewport.Height / 2 + 4) / scale;
        Logo.GetPointAtFractionLength(0, out Point end, out Point tangent);

        // Start almost vertically at the top and match the logo's direction at the join.
        var control2 = end - new Vector(tangent.X, tangent.Y) * 48;
        double controlY = startY + (end.Y - startY) * 0.16;
        double maxStartX = control2.X - (control2.Y - controlY) * tangent.X / tangent.Y;
        double startX = Math.Min(128 + viewport.Width * 0.22 / scale, maxStartX);
        var start = new Point(startX, startY);
        var control1 = new Point(startX, controlY);
        var figure = new PathFigure { StartPoint = start };
        figure.Segments.Add(new BezierSegment(control1, control2, end, isStroked: true));
        var path = new PathGeometry([figure]).GetFlattenedPathGeometry(0.15, ToleranceType.Absolute);
        return [.. Sample(path), .. LogoPoints.AsSpan(1)];
    }

    private static double SmoothStep(double value) => value * value * (3 - 2 * value);

    private static Brush MakeBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static Pen MakeInk()
    {
        var pen = new Pen(MakeBrush("#253523"), 18)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        return pen;
    }

    private static PathGeometry MakePath(string data, Transform? transform = null)
    {
        PathGeometry path = PathGeometry.CreateFromGeometry(Geometry.Parse(data));
        if (transform is not null)
            path.Transform = transform;
        // Bake the transform into the points so sampling and drawing use the same coordinates.
        path = path.GetFlattenedPathGeometry(0.15, ToleranceType.Absolute);
        path.Freeze();
        return path;
    }

    private static Point[] Sample(PathGeometry geometry)
    {
        var points = new Point[SamplesPerSection + 1];
        for (int i = 0; i < points.Length; i++)
            geometry.GetPointAtFractionLength((double)i / (points.Length - 1), out points[i], out _);
        return points;
    }

    private static void DrawThread(DrawingContext drawing, Point[] points, double tail, double head)
    {
        var trace = new StreamGeometry();
        using (var figure = trace.Open())
        {
            figure.BeginFigure(Interpolate(points, tail), isFilled: false, isClosed: false);
            for (int i = (int)tail + 1; i < head; i++)
                figure.LineTo(points[i], isStroked: true, isSmoothJoin: true);

            figure.LineTo(Interpolate(points, head), isStroked: true, isSmoothJoin: true);
        }
        drawing.DrawGeometry(null, Ink, trace);
    }

    private static Point Interpolate(Point[] points, double index)
    {
        int previous = Math.Min((int)index, points.Length - 2);
        return points[previous] + (points[previous + 1] - points[previous]) * (index - previous);
    }
}
