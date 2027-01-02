using System.Windows;
using System.Windows.Media;

namespace NovaLauncher;

/// <summary>An original, resolution-independent illustration for the home screen.</summary>
public sealed class LauncherWorldArt : FrameworkElement
{
    private static readonly Dictionary<string, SolidColorBrush> BrushesByColor = new();
    private static readonly DrawingGroup Scene = CreateScene();

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double scale = Math.Min(ActualWidth / 480, ActualHeight / 310);
        if (scale <= 0) return;
        dc.PushTransform(new TranslateTransform((ActualWidth - 480 * scale) / 2, (ActualHeight - 310 * scale) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawDrawing(Scene);
        dc.Pop();
        dc.Pop();
    }

    private static SolidColorBrush Brush(string color)
    {
        if (BrushesByColor.TryGetValue(color, out var brush)) return brush;
        brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)!);
        brush.Freeze();
        BrushesByColor[color] = brush;
        return brush;
    }

    private static Point P(double x, double y, double z) => new(240 + (x - y) * 8.6, 62 + (x + y) * 4.2 - z * 6.5);

    private static void Polygon(DrawingContext dc, string color, params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var c = geometry.Open())
        {
            c.BeginFigure(points[0], true, true);
            c.PolyLineTo(points.Skip(1).ToArray(), true, false);
        }
        geometry.Freeze();
        dc.DrawGeometry(Brush(color), null, geometry);
    }

    private static void Block(DrawingContext dc, double x, double y, double z, double w, double d, double h,
        string top, string left, string right)
    {
        var a = P(x, y, z + h);
        var b = P(x + w, y, z + h);
        var c = P(x + w, y + d, z + h);
        var e = P(x, y + d, z + h);
        Polygon(dc, right, b, c, P(x + w, y + d, z), P(x + w, y, z));
        Polygon(dc, left, e, c, P(x + w, y + d, z), P(x, y + d, z));
        Polygon(dc, top, a, b, c, e);
    }

    private static DrawingGroup CreateScene()
    {
        var scene = new DrawingGroup();
        using (var dc = scene.Open())
        {
            var glow = new RadialGradientBrush(Color.FromArgb(85, 89, 205, 169), Color.FromArgb(0, 35, 85, 76));
            glow.Freeze();
            dc.DrawEllipse(glow, null, new Point(255, 151), 220, 145);
            var orbit = new Pen(Brush("#435FAF9A"), 1);
            orbit.Freeze();
            dc.PushTransform(new RotateTransform(-15, 240, 162));
            dc.DrawEllipse(null, orbit, new Point(240, 162), 218, 68);
            dc.Pop();
            var random = new Random(412);
            for (int i = 0; i < 68; i++)
            {
                double x = 15 + random.NextDouble() * 450, y = 9 + random.NextDouble() * 276;
                double r = i % 12 == 0 ? 1.6 : .7;
                dc.DrawEllipse(Brush(i % 3 == 0 ? "#998FB7E6" : "#7791D8BC"), null, new Point(x, y), r, r);
            }
            var cells = new List<(int X, int Y, int Z, double R)>();
            var heights = new Dictionary<(int, int), int>();
            for (int x = 0; x < 21; x++)
            for (int y = 0; y < 19; y++)
            {
                double r = Math.Pow((x - 10) / 10.5, 2) + Math.Pow((y - 9) / 9.6, 2);
                if (r > 1 + .035 * Math.Sin(x * 2 + y)) continue;
                double peak = 8 * Math.Exp(-((x - 8) * (x - 8) / 16.0 + (y - 8) * (y - 8) / 18.0));
                int z = Math.Max(0, (int)Math.Round(1 + 2 * (1 - r) + peak + .5 * Math.Sin(x + y)));
                cells.Add((x, y, z, r));
                heights[(x, y)] = z;
            }
            foreach (var cell in cells.OrderBy(c => c.X + c.Y).ThenBy(c => c.X))
            {
                var (x, y, z, r) = cell;
                int bottom = -3 - (int)Math.Round((1 - r) * 4);
                string top = z >= 10 ? "#B9DCD5" : z >= 8 ? "#648E88" :
                    new[] { "#65AC87", "#72B593", "#5FA783" }[(x + y * 2) % 3];
                if (!heights.TryGetValue((x + 1, y), out int right) || right < z)
                {
                    int low = heights.ContainsKey((x + 1, y)) ? right : bottom;
                    Polygon(dc, "#385A56", P(x + 1, y, z), P(x + 1, y + 1, z), P(x + 1, y + 1, low), P(x + 1, y, low));
                }
                if (!heights.TryGetValue((x, y + 1), out int front) || front < z)
                {
                    int low = heights.ContainsKey((x, y + 1)) ? front : bottom;
                    Polygon(dc, "#4C7465", P(x, y + 1, z), P(x + 1, y + 1, z), P(x + 1, y + 1, low), P(x, y + 1, low));
                }
                Polygon(dc, top, P(x, y, z), P(x + 1, y, z), P(x + 1, y + 1, z), P(x, y + 1, z));
                if (z < 8 && r < .78 && (x * 17 + y * 11) % 9 == 0 && !(x > 8 && x < 15 && y > 6 && y < 13))
                {
                    Block(dc, x + .35, y + .35, z, .18, .18, 1.2, "#8A7D61", "#645C48", "#504839");
                    Block(dc, x + .03, y + .03, z + .8, .8, .8, .7, "#58AA7A", "#408D65", "#33714F");
                    Block(dc, x + .16, y + .16, z + 1.5, .54, .54, .65, "#78C991", "#51A775", "#3B855C");
                }
                if (x == 13 && y == 9)
                {
                    var p = P(x + .4, y + .4, z);
                    double a = p.X, b = p.Y;
                    Polygon(dc, "#497E79", new(a-17,b), new(a-17,b-39), new(a,b-53), new(a+17,b-39), new(a+17,b), new(a+12,b+3), new(a+12,b-36), new(a,b-46), new(a-12,b-36), new(a-12,b+3));
                    Polygon(dc, "#8CF5CF", new(a-15,b-1), new(a-15,b-38), new(a,b-50), new(a+15,b-38), new(a+15,b-1), new(a+12,b+1), new(a+12,b-36), new(a,b-46), new(a-12,b-36), new(a-12,b+1));
                    Polygon(dc, "#665BE7B9", new(a-11,b-35), new(a,b-44), new(a+11,b-35), new(a+11,b-1), new(a-11,b+2));
                    Polygon(dc, "#A8BFFFE2", new(a,b-29), new(a+5,b-18), new(a,b-7), new(a-5,b-18));
                }
            }
        }
        scene.Freeze();
        return scene;
    }
}
