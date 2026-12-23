using System.Drawing;
using GestureSign.Daemon.Triggers;

var checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
static List<Point> Path(params (int X, int Y)[] corners)
{
    var points = new List<Point> { new(corners[0].X, corners[0].Y) };
    foreach (var (x, y) in corners.Skip(1))
    {
        var from = points[^1];
        for (var step = 1; step <= 20; step++)
            points.Add(new(from.X + (x - from.X) * step / 20, from.Y + (y - from.Y) * step / 20));
    }
    return points;
}
static string Name(Rectangle screen, double scale, List<Point> stroke, params string[] configured)
{
    var zones = TouchScreenEdgeRecognizer.FindZones(screen, stroke[0], scale);
    return TouchScreenEdgeRecognizer.Recognize(zones, stroke, scale,
        name => configured.Length == 0 || configured.Contains(name));
}

// Every edge, at 100% and 200% scaling, on the main screen and on one to its left.
foreach (var scale in new[] { 1d, 2d })
foreach (var origin in new[] { new Point(0, 0), new Point(-3000, 200) })
{
    var screen = new Rectangle(origin, new Size(2880, 1920));
    int L = screen.Left, T = screen.Top, R = screen.Right - 1, B = screen.Bottom - 1, X = L + 1440, Y = T + 960, D = (int)(150 * scale);
    string At(params (int, int)[] path) => Name(screen, scale, Path(path));

    Check(At((X, T), (X, T + D)) == "TouchScreenEdge.Top.Down", "top edge inward");
    Check(At((X, B), (X, B - D)) == "TouchScreenEdge.Bottom.Up", "bottom edge inward");
    Check(At((L, Y), (L + D, Y)) == "TouchScreenEdge.Left.Right", "left edge inward");
    Check(At((R, Y), (R - D, Y)) == "TouchScreenEdge.Right.Left", "right edge inward");
    Check(At((R - (int)(40 * scale), Y), (R - (int)(40 * scale) - D, Y + D / 4)) == "TouchScreenEdge.Right.Left", "late first contact and slight slope");

    Check(At((X, T), (X - D, T)) == "TouchScreenEdge.Top.Left" && At((X, T), (X + D, T)) == "TouchScreenEdge.Top.Right", "slide along top");
    Check(At((X, B), (X - D, B)) == "TouchScreenEdge.Bottom.Left" && At((X, B), (X + D, B)) == "TouchScreenEdge.Bottom.Right", "slide along bottom");
    Check(At((L, Y), (L, Y - D)) == "TouchScreenEdge.Left.Up" && At((L, Y), (L, Y + D)) == "TouchScreenEdge.Left.Down", "slide along left");
    Check(At((R, Y), (R, Y - D)) == "TouchScreenEdge.Right.Up" && At((R, Y), (R, Y + D)) == "TouchScreenEdge.Right.Down", "slide along right");
    Check(At((X, T), (X + 3, T + 3)) == "TouchScreenEdge.Top" && At((R, Y)) == "TouchScreenEdge.Right", "taps");

    Check(At((X, Y), (X, Y + D)) == null && At((X, Y)) == null, "middle of the screen is not an edge");
    Check(At((X, Y), (X, B)) == null, "ending at an edge is not starting at it");
    Check(At((L + (int)(60 * scale), Y), (L + (int)(60 * scale) + D, Y)) == null, "inward swipe must start at the edge");
    Check(At((L, Y), (L + D, Y + D)) == null, "diagonal stroke stays available for drawn gestures");
    Check(At((L, Y), (L + D * 2, Y), (L + D * 2, Y + D)) == null, "L shape from an edge stays a drawn gesture");
    Check(At((X, T), (X, T + D), (X, T + 2)) == null, "swiping in and back out does nothing");

    // Title-bar buttons stay usable, but an inward swipe from there works.
    Check(At((R - 5, T + 5)) == null && At((L + 5, T + 5)) == null, "tap on title-bar button is ignored");
    Check(At((L + 5, T + 2), (L + 5, T + D)) == "TouchScreenEdge.Top.Down", "inward swipe from a top corner");
}

// In a corner the configured gesture wins over an unconfigured nearer edge.
var main = new Rectangle(0, 0, 1920, 1080);
var corner = Path((4, 1078), (204, 1078));
Check(Name(main, 1, corner) == "TouchScreenEdge.Bottom.Right", "nearest edge wins in a corner");
Check(Name(main, 1, corner, "TouchScreenEdge.Left.Right") == "TouchScreenEdge.Left.Right", "only configured corner gesture is used");
Check(Name(main, 1, Path((960, 0), (960, 200)), "TouchScreenEdge.Top") == null, "a swipe without an action falls through to drawn gestures");

// A touch-free area deeper than the usual start zone still starts inward swipes.
string Shielded(params (int, int)[] path)
{
    var stroke = Path(path);
    var zones = TouchScreenEdgeRecognizer.FindZones(main, stroke[0], 1, shielded: true);
    return TouchScreenEdgeRecognizer.Recognize(zones, stroke, 1, _ => true);
}
Check(Shielded((960, 120), (960, 300)) == "TouchScreenEdge.Top.Down", "inward swipe from deep inside a touch-free area");
Check(Shielded((1900, 6)) == "TouchScreenEdge.Top", "tap over title-bar buttons counts where touch cannot reach them");

var names = TouchScreenEdgeRecognizer.GestureNames(Enum.GetValues<TouchScreenEdgeRecognizer.Edge>()
    .Select(edge => new TouchScreenEdgeRecognizer.Zone(edge, true, true))).ToList();
Check(names.Count == 16 && names.Distinct().Count() == 16, "four edges with a tap, two slides and an inward swipe each");
Check(names.Count(TouchScreenEdgeRecognizer.IsTap) == 4, "taps are distinguished from swipes");
Console.WriteLine($"PASS: {checks} touchscreen edge checks.");
