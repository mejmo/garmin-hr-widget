using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace HeartRateWidget;

/// <summary>
/// Smooth, continuously scrolling heart-rate chart: a Catmull-Rom curve with a
/// soft glow, a gradient fill underneath and a pulsing dot on the latest value.
/// The owner calls <see cref="InvalidateVisual"/> every frame.
/// </summary>
public sealed class HeartRateChart : FrameworkElement
{
    public List<(DateTime Time, int Bpm)> Samples { get; } = new();
    public double SpanSeconds { get; set; } = 300;
    public Color LineColor { get; set; } = Color.FromRgb(0xFF, 0x3D, 0x68);
    public bool Live { get; set; }

    private double _lo = double.NaN, _hi = double.NaN, _span = double.NaN;
    private DateTime _lastFrame = DateTime.UtcNow;

    private static readonly Typeface LabelFace = new(new FontFamily("Bahnschrift"), FontStyles.Normal,
        FontWeights.Normal, FontStretches.Normal);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 10 || h < 10) return;

        var now = DateTime.UtcNow;
        double frameDt = Math.Clamp((now - _lastFrame).TotalSeconds, 0, 0.25);
        _lastFrame = now;
        // Until a full span of history exists, stretch what we have across the width
        // (at least 60 s), easing so the axis never jumps.
        double history = Samples.Count > 0 ? (now - Samples[0].Time).TotalSeconds : 0;
        double targetSpan = Math.Clamp(history, 60, SpanSeconds);
        _span = double.IsNaN(_span) ? targetSpan : _span + (targetSpan - _span) * (1 - Math.Exp(-frameDt * 3));
        double span = _span;
        var start = now.AddSeconds(-span);

        const double top = 6;
        double bottom = h - 2;
        DrawGrid(dc, w, top, bottom);

        // Visible samples (+ one just before the edge so the curve enters smoothly).
        var pts = new List<(double T, double V)>();
        for (int i = 0; i < Samples.Count; i++)
        {
            var (t, v) = Samples[i];
            if (t < start && (i + 1 >= Samples.Count || Samples[i + 1].Time < start)) continue;
            pts.Add(((t - start).TotalSeconds, v));
        }
        if (Live && pts.Count > 0)
            pts.Add(((now - start).TotalSeconds, pts[^1].V)); // extend to "now" so it glides

        if (pts.Count < 2)
        {
            DrawCentered(dc, Live ? "collecting…" : "waiting for heart rate…", w, (top + bottom) / 2);
            return;
        }

        pts = Downsample(pts, Math.Max(24, (int)(w / 3)));

        // Y range eases toward the target so the chart never jumps.
        double vmin = pts.Min(p => p.V), vmax = pts.Max(p => p.V);
        if (vmax - vmin < 14) { double mid = (vmax + vmin) / 2; vmin = mid - 7; vmax = mid + 7; }
        double targetLo = vmin - 3, targetHi = vmax + 3;
        if (double.IsNaN(_lo)) { _lo = targetLo; _hi = targetHi; }
        double k = 1 - Math.Exp(-frameDt * 4);
        _lo += (targetLo - _lo) * k;
        _hi += (targetHi - _hi) * k;

        Point Map((double T, double V) p) => new(
            p.T / span * w,
            bottom - (p.V - _lo) / (_hi - _lo) * (bottom - top));
        var screen = pts.Select(Map).ToList();

        var line = BuildCurve(screen, closeTo: null);
        var area = BuildCurve(screen, closeTo: bottom);

        var c = LineColor;
        var fill = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(0x70, c.R, c.G, c.B), 0),
                new(Color.FromArgb(0x22, c.R, c.G, c.B), 0.55),
                new(Color.FromArgb(0x00, c.R, c.G, c.B), 1),
            },
            new Point(0, top), new Point(0, bottom)) { MappingMode = BrushMappingMode.Absolute };
        fill.Freeze();
        dc.DrawGeometry(fill, null, area);

        // Glow (two soft wide strokes) + crisp line.
        dc.DrawGeometry(null, Pen(Color.FromArgb(0x1E, c.R, c.G, c.B), 10), line);
        dc.DrawGeometry(null, Pen(Color.FromArgb(0x3C, c.R, c.G, c.B), 5), line);
        dc.DrawGeometry(null, Pen(c, 2.2), line);

        // Latest value: soft halo + dot.
        if (Live)
        {
            var end = screen[^1];
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x40, c.R, c.G, c.B)), null, end, 7, 7);
            dc.DrawEllipse(Brushes.White, Pen(c, 2), end, 3.4, 3.4);
        }
    }

    private static List<(double T, double V)> Downsample(List<(double T, double V)> pts, int max)
    {
        if (pts.Count <= max) return pts;
        double t0 = pts[0].T, t1 = pts[^1].T, bucket = (t1 - t0) / (max - 1);
        var outPts = new List<(double, double)> { pts[0] };
        int i = 1;
        for (int b = 1; b < max - 1; b++)
        {
            double edge = t0 + bucket * (b + 0.5);
            double sumT = 0, sumV = 0; int n = 0;
            while (i < pts.Count - 1 && pts[i].T < edge) { sumT += pts[i].T; sumV += pts[i].V; n++; i++; }
            if (n > 0) outPts.Add((sumT / n, sumV / n));
        }
        outPts.Add(pts[^1]);
        return outPts;
    }

    /// <summary>Catmull-Rom spline through the points, as cubic Béziers.</summary>
    private static StreamGeometry BuildCurve(IReadOnlyList<Point> p, double? closeTo)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            if (closeTo is double b)
            {
                ctx.BeginFigure(new Point(p[0].X, b), true, true);
                ctx.LineTo(p[0], false, false);
            }
            else
            {
                ctx.BeginFigure(p[0], false, false);
            }
            for (int i = 0; i < p.Count - 1; i++)
            {
                var p0 = i > 0 ? p[i - 1] : p[i];
                var p1 = p[i];
                var p2 = p[i + 1];
                var p3 = i + 2 < p.Count ? p[i + 2] : p2;
                var cp1 = new Point(p1.X + (p2.X - p0.X) / 6, p1.Y + (p2.Y - p0.Y) / 6);
                var cp2 = new Point(p2.X - (p3.X - p1.X) / 6, p2.Y - (p3.Y - p1.Y) / 6);
                ctx.BezierTo(cp1, cp2, p2, true, true);
            }
            if (closeTo is double b2)
                ctx.LineTo(new Point(p[^1].X, b2), false, false);
        }
        g.Freeze();
        return g;
    }

    private static Pen Pen(Color c, double thickness)
    {
        var pen = new Pen(new SolidColorBrush(c), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };
        pen.Freeze();
        return pen;
    }

    private static void DrawGrid(DrawingContext dc, double w, double top, double bottom)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)), 1)
        {
            DashStyle = new DashStyle(new double[] { 2, 4 }, 0),
        };
        pen.Freeze();
        foreach (var f in new[] { 0.0, 0.5, 1.0 })
        {
            double y = Math.Round(top + f * (bottom - top)) + 0.5;
            dc.DrawLine(pen, new Point(0, y), new Point(w, y));
        }
    }

    private void DrawCentered(DrawingContext dc, string text, double w, double y)
    {
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            LabelFace, 11, new SolidColorBrush(Color.FromRgb(0x8A, 0x93, 0xA3)),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(ft, new Point((w - ft.Width) / 2, y - ft.Height / 2));
    }
}
