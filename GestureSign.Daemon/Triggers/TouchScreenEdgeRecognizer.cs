using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace GestureSign.Daemon.Triggers
{
    /// <summary>
    /// Decides which touchscreen edge gesture a single-finger stroke is. Pure
    /// geometry in screen pixels; distances are given for 100% display scaling
    /// and grow with the scale so they stay the same physical size.
    /// </summary>
    internal static class TouchScreenEdgeRecognizer
    {
        public const string Prefix = "TouchScreenEdge";

        // Taps and slides along an edge accept this share of the screen.
        private const int SlideZonePercent = 12;
        // Inward swipes must really start at the edge, so that ordinary strokes
        // drawn near it are left alone.
        private const double InwardZone = 48;
        internal const double MaxTapTravel = 30;
        private const double MinSwipeTravel = 60;
        private const double DominanceRatio = 1.2;
        // Direct distance divided by the finger's path. Rejects L shapes and
        // other drawn gestures that merely begin at an edge.
        private const double MinInwardStraightness = 0.85;
        private const double CaptionButtonWidth = 180;
        private const double CaptionButtonHeight = 72;

        public enum Edge { Top, Bottom, Left, Right }

        public readonly record struct Zone(Edge Edge, bool Slide, bool Inward);

        /// <summary>
        /// The edges the start point belongs to, nearest first. Swiping in from the
        /// taskbar's side is left to the taskbar.
        /// </summary>
        public static List<Zone> FindZones(Rectangle bounds, Point start, double scale, bool shielded = false, string taskbarSide = null)
        {
            var zones = new List<Zone>();
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return zones;

            var x = start.X - bounds.Left;
            var y = start.Y - bounds.Top;
            var slideWidth = Math.Max(1, bounds.Width * SlideZonePercent / 100);
            var slideHeight = Math.Max(1, bounds.Height * SlideZonePercent / 100);
            // Title-bar buttons live in the top corners. A tap there belongs to
            // the application, while an inward swipe cannot be mistaken for one.
            var captionButtons = y <= CaptionButtonHeight * scale &&
                (x <= CaptionButtonWidth * scale || x >= bounds.Width - CaptionButtonWidth * scale);

            var nearest = new[]
            {
                (Edge: Edge.Top, Distance: y, Slide: slideHeight),
                (Edge: Edge.Bottom, Distance: bounds.Height - 1 - y, Slide: slideHeight),
                (Edge: Edge.Left, Distance: x, Slide: slideWidth),
                (Edge: Edge.Right, Distance: bounds.Width - 1 - x, Slide: slideWidth)
            }.OrderBy(item => item.Distance).ToArray();

            bool IsTaskbar(Edge edge) => edge.ToString() == taskbarSide;
            var shieldedEdge = shielded ? nearest.First(item => !IsTaskbar(item.Edge)).Edge : (Edge?)null;
            var slideTaken = captionButtons;
            foreach (var item in nearest)
            {
                // Only the nearest edge owns taps and slides in a corner.
                var slide = !slideTaken && item.Distance <= item.Slide;
                slideTaken |= slide;
                var inward = !IsTaskbar(item.Edge) && (item.Edge == shieldedEdge || item.Distance <= InwardZone * scale);
                if (slide || inward)
                    zones.Add(new Zone(item.Edge, slide, inward));
            }
            return zones;
        }

        public static IEnumerable<string> GestureNames(IEnumerable<Zone> zones)
        {
            foreach (var zone in zones)
            {
                if (zone.Slide)
                {
                    yield return TapName(zone.Edge);
                    foreach (var direction in IsVertical(zone.Edge) ? new[] { "Up", "Down" } : new[] { "Left", "Right" })
                        yield return $"{Prefix}.{zone.Edge}.{direction}";
                }
                if (zone.Inward)
                    yield return InwardName(zone.Edge);
            }
        }

        /// <summary>Names the stroke, considering only gestures that have an action.</summary>
        public static string Recognize(IReadOnlyList<Zone> zones, IReadOnlyList<Point> stroke, double scale, Func<string, bool> hasAction)
        {
            if (zones == null || zones.Count == 0 || stroke == null || stroke.Count == 0)
                return null;

            var start = stroke[0];
            if (stroke.All(point => Distance(start, point) <= MaxTapTravel * scale))
                return zones.Where(zone => zone.Slide).Select(zone => TapName(zone.Edge)).FirstOrDefault(hasAction);

            var end = stroke[stroke.Count - 1];
            foreach (var zone in zones)
            {
                if (zone.Inward && IsInwardSwipe(zone.Edge, stroke, scale) && hasAction(InwardName(zone.Edge)))
                    return InwardName(zone.Edge);
                if (!zone.Slide)
                    continue;
                var name = SlideName(zone.Edge, end.X - start.X, end.Y - start.Y, scale);
                if (name != null && hasAction(name))
                    return name;
            }
            return null;
        }

        public static bool IsTap(string gestureName)
            => gestureName != null && gestureName.Count(character => character == '.') == 1;

        /// <summary>Left and right edges are slid vertically, top and bottom horizontally.</summary>
        public static bool IsVertical(Edge edge) => edge == Edge.Left || edge == Edge.Right;

        public static string TapName(Edge edge) => $"{Prefix}.{edge}";

        public static string InwardName(Edge edge) => edge switch
        {
            Edge.Top => $"{Prefix}.Top.Down",
            Edge.Bottom => $"{Prefix}.Bottom.Up",
            Edge.Left => $"{Prefix}.Left.Right",
            _ => $"{Prefix}.Right.Left"
        };

        private static bool IsInwardSwipe(Edge edge, IReadOnlyList<Point> stroke, double scale)
        {
            var dx = stroke[stroke.Count - 1].X - stroke[0].X;
            var dy = stroke[stroke.Count - 1].Y - stroke[0].Y;
            var (inward, across) = edge switch
            {
                Edge.Top => (dy, dx),
                Edge.Bottom => (-dy, dx),
                Edge.Left => (dx, dy),
                _ => (-dx, dy)
            };
            if (inward < MinSwipeTravel * scale || inward <= Math.Abs(across) * DominanceRatio)
                return false;

            var path = 0d;
            for (var index = 1; index < stroke.Count; index++)
                path += Distance(stroke[index - 1], stroke[index]);
            return Distance(stroke[0], stroke[stroke.Count - 1]) >= path * MinInwardStraightness;
        }

        private static string SlideName(Edge edge, int dx, int dy, double scale)
        {
            var along = IsVertical(edge) ? dy : dx;
            var across = IsVertical(edge) ? dx : dy;
            if (Math.Abs(along) < MinSwipeTravel * scale || Math.Abs(along) <= Math.Abs(across) * DominanceRatio)
                return null;
            var direction = IsVertical(edge) ? (along < 0 ? "Up" : "Down") : (along < 0 ? "Left" : "Right");
            return $"{Prefix}.{edge}.{direction}";
        }

        private static double Distance(Point first, Point second)
        {
            double dx = second.X - first.X, dy = second.Y - first.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
