using System.Drawing;
using GestureSign.Daemon.Filtration;
using GestureSign.Daemon.Triggers;
using GestureSign.Foundation.Input;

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
Check(Shielded((1900, 6)) == null, "a tap on title-bar buttons belongs to them, as the shielded area hands it on");

// The taskbar's side keeps taps and slides but has no inward swipe.
var inwardSwipes = new Dictionary<string, List<Point>>
{
    [TaskbarSide.Top] = Path((960, 0), (960, 200)),
    [TaskbarSide.Bottom] = Path((960, 1079), (960, 880)),
    [TaskbarSide.Left] = Path((0, 540), (200, 540)),
    [TaskbarSide.Right] = Path((1919, 540), (1720, 540))
};
foreach (var taskbar in inwardSwipes.Keys)
foreach (var shielded in new[] { false, true })
{
    string Swipe(List<Point> path) => TouchScreenEdgeRecognizer.Recognize(
        TouchScreenEdgeRecognizer.FindZones(main, path[0], 1, shielded, taskbar), path, 1, _ => true);
    foreach (var (side, path) in inwardSwipes)
        Check(Swipe(path) == null == (side == taskbar), $"inward swipe from {side} with the taskbar at {taskbar}");
    Check(Swipe([inwardSwipes[taskbar][0]]) == "TouchScreenEdge." + taskbar, "tap on the taskbar's side");
}
string Side(int left, int top, int right, int bottom) => TaskbarSide.FromBounds(left, top, right, bottom, 0, 0, 1920, 1080);
Check(Side(0, 1032, 1920, 1080) == TaskbarSide.Bottom && Side(0, 1078, 1920, 1126) == TaskbarSide.Bottom, "taskbar at the bottom, also when hidden");
Check(Side(0, 0, 1920, 48) == TaskbarSide.Top && Side(0, -46, 1920, 2) == TaskbarSide.Top, "taskbar at the top, also when hidden");
Check(Side(0, 0, 62, 1080) == TaskbarSide.Left && Side(-60, 0, 2, 1080) == TaskbarSide.Left, "taskbar on the left, also when hidden");
Check(Side(1858, 0, 1920, 1080) == TaskbarSide.Right && Side(1918, 0, 1980, 1080) == TaskbarSide.Right, "taskbar on the right, also when hidden");
Check(Side(0, 0, 0, 0) == null, "no visible taskbar");

// Taps in the shielded area are told from swipes for every finger.
var taps = new TouchTapTracker();
TouchTap Tap(uint id, int milliseconds, params (int, int)[] path)
{
    var points = Path(path);
    taps.Down(id, points[0], 1000, TouchScreenEdgeRecognizer.MaxTapTravel);
    foreach (var point in points) taps.Move(id, point);
    return taps.Up(id, points[^1], 1000 + milliseconds, out _);
}
Check(Tap(1, 80, (5, 5)) == TouchTap.Tap && Tap(1, 200, (5, 5), (12, 9)) == TouchTap.Tap, "tap with a little movement");
Check(Tap(1, 900, (5, 5)) == TouchTap.LongPress, "press and hold");
Check(Tap(1, 80, (5, 5), (200, 5)) == TouchTap.None && Tap(1, 200, (5, 5), (200, 5), (5, 5)) == TouchTap.None, "a swipe is no tap, even back to its start");
taps.Down(1, new Point(5, 5), 0, 30); taps.Down(2, new Point(5, 300), 20, 30); taps.Move(1, new Point(90, 5));
Check(taps.Up(2, new Point(5, 300), 90, out var tapped) == TouchTap.Tap && tapped == new Point(5, 300), "second finger taps while the first one swipes");
Check(taps.Up(1, new Point(90, 5), 100, out _) == TouchTap.None, "the first finger still swipes");
taps.Down(1, new Point(5, 5), 0, 30); taps.Cancel(1);
Check(taps.Up(1, new Point(5, 5), 50, out _) == TouchTap.None && taps.Up(9, new Point(5, 5), 50, out _) == TouchTap.None, "canceled and unknown touches are no taps");

var names = TouchScreenEdgeRecognizer.GestureNames(Enum.GetValues<TouchScreenEdgeRecognizer.Edge>()
    .Select(edge => new TouchScreenEdgeRecognizer.Zone(edge, true, true))).ToList();
Check(names.Count == 16 && names.Distinct().Count() == 16, "four edges with a tap, two slides and an inward swipe each");
Check(names.Count(TouchScreenEdgeRecognizer.IsTap) == 4, "taps are distinguished from swipes");
Console.WriteLine($"PASS: {checks} touchscreen edge checks.");
