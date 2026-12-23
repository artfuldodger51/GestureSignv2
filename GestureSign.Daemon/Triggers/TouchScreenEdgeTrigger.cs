using GestureSign.Common.Applications;
using GestureSign.Common.Input;
using GestureSign.Common.Log;
using GestureSign.Daemon.Input;
using GestureSign.Daemon.Native;
using GestureSign.Foundation.Input;
using ManagedWinapi.Windows;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GestureSign.Daemon.Triggers
{
    /// <summary>
    /// Single-finger touchscreen edge gestures: taps, slides along an edge and
    /// swipes inward from an edge. Independent of the touchpad edge trigger.
    /// </summary>
    class TouchScreenEdgeTrigger : Trigger
    {
        private const double ContinuousActionStep = 36;
        private PendingEdge _pending;

        public TouchScreenEdgeTrigger()
        {
            var capture = PointCapture.Instance;
            capture.CaptureStarted += PointCapture_CaptureStarted;
            capture.PointCaptured += PointCapture_PointCaptured;
            capture.BeforePointsCaptured += PointCapture_BeforePointsCaptured;
            capture.CaptureCanceled += (_, _) => _pending = null;
            capture.TouchScreenEdgePreview = Preview;
        }

        private void PointCapture_CaptureStarted(object sender, PointsCapturedEventArgs e)
        {
            _pending = null;
            var capture = PointCapture.Instance;
            // An ignored or excluded fullscreen application has already refused
            // this capture. The edges must respect that choice as well.
            if (capture.Mode == CaptureMode.Training || capture.SourceDevice != Devices.TouchScreen || e.Cancel ||
                e.Points == null || e.Points.Count != 1 || e.Points[0].Count == 0)
                return;

            var start = e.Points[0][0];
            var bounds = Screen.FromPoint(start).Bounds;
            var scale = Math.Max(1d, DpiHelper.GetScreenDpi(start) / 96d);
            var zones = TouchScreenEdgeRecognizer.FindZones(bounds, start, scale, Filtration.TouchScreenEdgeShield.Covers(start), TaskbarSide.Current());
            if (zones.Count == 0)
                return;

            // Decide the target now. A Windows panel opened by the same swipe can
            // take the foreground before the finger is lifted.
            var target = ApplicationManager.Instance.GetTouchScreenEdgeTarget(PointInsideScreen(bounds, start));
            var actions = ApplicationManager.Instance.PrepareTouchScreenEdge(
                target, TouchScreenEdgeRecognizer.GestureNames(zones), out var applications);
            if (actions.Count == 0)
            {
                Logging.LogMessage($"TouchScreen edge capture ignored. Reason=NoAction, Edges={string.Join(",", zones.Select(zone => zone.Edge))}, Point={start.X},{start.Y}");
                return;
            }

            _pending = new PendingEdge(zones, scale, target, applications, actions, start);
            e.ForceCapture = true;
            e.RequiredContactCount = 1;
            e.BlockTouchInputThreshold = 0;
            Logging.LogMessage($"TouchScreen edge capture accepted. Edges={string.Join(",", zones.Select(zone => zone.Edge))}, Point={start.X},{start.Y}, Target={target.HWnd}/{target.ClassName}");
        }

        private void PointCapture_PointCaptured(object sender, PointsCapturedEventArgs e)
        {
            if (!TryGetStroke(e, out var stroke))
                return;

            var pending = _pending;
            pending.ContinuousName ??= TouchScreenEdgeRecognizer.Recognize(pending.Zones, stroke, pending.Scale,
                name => !TouchScreenEdgeRecognizer.IsTap(name) && HasContinuousAction(pending, name));
            if (pending.ContinuousName == null)
                return;

            var start = stroke[0];
            var current = stroke[stroke.Count - 1];
            var vertical = IsVerticalMotion(pending.ContinuousName);
            var position = vertical ? current.Y : current.X;
            pending.ContinuousAnchor ??= vertical ? start.Y : start.X;

            var delta = position - pending.ContinuousAnchor.Value;
            var step = Math.Max(1, (int)Math.Round(ContinuousActionStep * pending.Scale));
            var fireCount = Math.Min(4, Math.Abs(delta) / step);
            if (fireCount == 0)
                return;

            // Moving back along the edge runs the opposite direction's action.
            var name = DirectionName(pending.ContinuousName, vertical, delta);
            if (HasContinuousAction(pending, name))
            {
                var actions = ContinuousActions(pending, name);
                for (var index = 0; index < fireCount; index++)
                    Fire(pending, actions, e.Points);
                Logging.LogMessage($"TouchScreen edge action fired continuously. Edge={name}, Steps={fireCount}");
            }
            pending.ContinuousAnchor += Math.Sign(delta) * step * fireCount;
        }

        private void PointCapture_BeforePointsCaptured(object sender, PointsCapturedEventArgs e)
        {
            var pending = _pending;
            var isStroke = TryGetStroke(e, out var stroke);
            _pending = null;
            if (pending == null || !isStroke)
                return;

            if (pending.ContinuousName != null)
            {
                Logging.LogMessage($"TouchScreen edge trigger completed after continuous action. Edge={pending.ContinuousName}");
                e.Cancel = true;
                return;
            }

            var name = TouchScreenEdgeRecognizer.Recognize(pending.Zones, stroke, pending.Scale, pending.Actions.ContainsKey);
            if (name == null)
            {
                // Leave the stroke to ordinary gesture recognition.
                Logging.LogMessage("TouchScreen edge trigger canceled. Reason=NoMatchingEdgeGesture");
                return;
            }

            Logging.LogMessage($"TouchScreen edge trigger fired. Edge={name}, Actions={pending.Actions[name].Count}");
            e.Cancel = true;
            Fire(pending, pending.Actions[name], e.Points);
        }

        /// <summary>The edge swipe the finger is currently drawing, for the on-screen action name.</summary>
        private (string GestureName, IAction Action) Preview(IReadOnlyList<List<Point>> strokes)
        {
            var pending = _pending;
            if (pending == null || strokes == null || strokes.Count != 1)
                return default;
            var name = TouchScreenEdgeRecognizer.Recognize(pending.Zones, strokes[0], pending.Scale, pending.Actions.ContainsKey);
            return name == null || TouchScreenEdgeRecognizer.IsTap(name) ? default : (name, pending.Actions[name][0]);
        }

        private bool TryGetStroke(PointsCapturedEventArgs e, out List<Point> stroke)
        {
            stroke = null;
            if (_pending == null || PointCapture.Instance.Mode == CaptureMode.Training ||
                PointCapture.Instance.SourceDevice != Devices.TouchScreen ||
                e?.Points == null || e.Points.Count != 1 || e.Points[0] == null || e.Points[0].Count == 0)
                return false;
            stroke = e.Points[0];
            return true;
        }

        private void Fire(PendingEdge pending, List<IAction> actions, List<List<Point>> points)
        {
            ApplicationManager.Instance.UseCaptureTarget(pending.Target, pending.Applications);
            OnTriggerFired(new TriggerFiredEventArgs(actions, pending.Start, points.Select(stroke => stroke.ToList()).ToList()));
        }

        private static bool HasContinuousAction(PendingEdge pending, string name)
            => ContinuousActions(pending, name).Count != 0;

        private static List<IAction> ContinuousActions(PendingEdge pending, string name)
            => pending.Actions.TryGetValue(name, out var actions)
                ? actions.Where(action => TouchPadEdgeTrigger.IsContinuousEdgeAction(action, IsVerticalMotion(name))).ToList()
                : new List<IAction>();

        private static bool IsVerticalMotion(string gestureName)
            => gestureName.EndsWith(".Up", StringComparison.Ordinal) || gestureName.EndsWith(".Down", StringComparison.Ordinal);

        private static string DirectionName(string gestureName, bool vertical, int delta)
            => gestureName.Substring(0, gestureName.LastIndexOf('.') + 1) +
               (vertical ? (delta < 0 ? "Up" : "Down") : (delta < 0 ? "Left" : "Right"));

        private static Point PointInsideScreen(Rectangle bounds, Point start)
        {
            var marginX = bounds.Width / 6;
            var marginY = bounds.Height / 6;
            return new Point(
                Math.Clamp(start.X, bounds.Left + marginX, bounds.Right - marginX),
                Math.Clamp(start.Y, bounds.Top + marginY, bounds.Bottom - marginY));
        }

        private sealed class PendingEdge
        {
            public PendingEdge(List<TouchScreenEdgeRecognizer.Zone> zones, double scale, SystemWindow target,
                IApplication[] applications, Dictionary<string, List<IAction>> actions, Point start)
            {
                Zones = zones;
                Scale = scale;
                Target = target;
                Applications = applications;
                Actions = actions;
                Start = start;
            }

            public List<TouchScreenEdgeRecognizer.Zone> Zones { get; }
            public double Scale { get; }
            public SystemWindow Target { get; }
            public IApplication[] Applications { get; }
            public Dictionary<string, List<IAction>> Actions { get; }
            public Point Start { get; }
            public string ContinuousName { get; set; }
            public int? ContinuousAnchor { get; set; }
        }
    }
}
