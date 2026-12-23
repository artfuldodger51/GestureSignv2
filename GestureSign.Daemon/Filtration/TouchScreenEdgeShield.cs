using GestureSign.Common.Applications;
using GestureSign.Common.Configuration;
using GestureSign.Common.Input;
using GestureSign.Common.Log;
using GestureSign.Daemon.Input;
using GestureSign.Daemon.Native;
using GestureSign.Daemon.Triggers;
using GestureSign.Foundation.Input;
using ManagedWinapi.Windows;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GestureSign.Daemon.Filtration
{
    /// <summary>
    /// Keeps swipes that start at a screen edge away from the applications
    /// underneath. Invisible windows along the edges receive the whole touch,
    /// while gestures are still read from the touchscreen's raw input.
    /// Taps are handed on, and mouse and pen input passes through.
    /// </summary>
    internal sealed class TouchScreenEdgeShield : IDisposable
    {
        private const int PollMilliseconds = 100;
        private const int ReconcileEveryPolls = 5;
        private const int PreviewMilliseconds = 1500;

        private readonly Timer _timer = new Timer { Interval = PollMilliseconds };
        private readonly List<ShieldWindow> _windows = new List<ShieldWindow>();
        private static volatile Rectangle[] _activeAreas = Array.Empty<Rectangle>();
        private int _polls;
        private Rectangle[] _layout = Array.Empty<Rectangle>();
        private int[] _sizes;
        private long _previewUntil;

        public TouchScreenEdgeShield()
        {
            _timer.Tick += (_, _) => Poll();
            _timer.Start();
        }

        /// <summary>Whether swipes from this point are currently kept from applications.</summary>
        public static bool Covers(Point point) => _activeAreas.Any(area => area.Contains(point));

        private void Poll()
        {
            try
            {
                foreach (var window in _windows)
                    window.RefreshPassThrough();
                if (_polls++ % ReconcileEveryPolls == 0)
                    Reconcile();
            }
            catch (Exception ex)
            {
                Logging.LogException(ex);
                _timer.Stop();
                Clear();
            }
        }

        private void Reconcile()
        {
            var sizes = new[]
            {
                AppConfig.TouchScreenShieldLeft, AppConfig.TouchScreenShieldTop,
                AppConfig.TouchScreenShieldRight, AppConfig.TouchScreenShieldBottom
            };
            // Show the new area for a moment after it was changed in the settings.
            if (_sizes != null && !_sizes.SequenceEqual(sizes))
                _previewUntil = Environment.TickCount64 + PreviewMilliseconds;
            _sizes = sizes;

            var layout = IsActive() ? Layout(sizes) : Array.Empty<Rectangle>();
            if (!layout.SequenceEqual(_layout))
            {
                Clear();
                foreach (var area in layout)
                    _windows.Add(new ShieldWindow(area, LetTapThrough));
                _layout = layout;
                _activeAreas = layout;
                Logging.LogMessage($"TouchScreen edge shield updated. Areas={string.Join(";", layout)}");
            }

            var preview = Environment.TickCount64 < _previewUntil;
            foreach (var window in _windows)
                window.Refresh(preview);
        }

        private static bool IsActive()
            => AppConfig.RegisterTouchScreen &&
               PointCapture.Instance.Mode == CaptureMode.Normal &&
               IsUsable(SystemWindow.ForegroundWindow);

        /// <summary>
        /// Windows does not let taps be handed on to an application that runs as
        /// administrator while GestureSign does not, so its edges stay untouched.
        /// </summary>
        private static bool IsUsable(SystemWindow foreground)
            => !ApplicationManager.Instance.IsTouchScreenGestureExcluded(foreground) &&
               (Environment.IsPrivilegedProcess || foreground == null || !IsElevated(foreground.HWnd));

        private static bool IsElevated(IntPtr window)
        {
            const int processQueryLimitedInformation = 0x1000, tokenQuery = 0x8, tokenElevation = 20, accessDenied = 5;
            GetWindowThreadProcessId(window, out var processId);
            var process = OpenProcess(processQueryLimitedInformation, false, processId);
            if (process == IntPtr.Zero)
                return false;
            try
            {
                if (!OpenProcessToken(process, tokenQuery, out var token))
                    return Marshal.GetLastWin32Error() == accessDenied;
                try
                {
                    return GetTokenInformation(token, tokenElevation, out var elevated, sizeof(int), out _) && elevated != 0;
                }
                finally
                {
                    CloseHandle(token);
                }
            }
            finally
            {
                CloseHandle(process);
            }
        }

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(int access, bool inherit, uint processId);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);

        [DllImport("advapi32.dll")]
        private static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int size, out int returned);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        private static Rectangle[] Layout(int[] sizes)
        {
            // An edge where gestures are switched off must stay usable for touch.
            var excluded = new[]
            {
                AppConfig.TouchScreenBlockLeftPercent, AppConfig.TouchScreenBlockTopPercent,
                AppConfig.TouchScreenBlockRightPercent, AppConfig.TouchScreenBlockBottomPercent
            };
            // Swiping in from the taskbar's side belongs to the taskbar.
            var taskbar = Array.IndexOf(new[] { TaskbarSide.Left, TaskbarSide.Top, TaskbarSide.Right, TaskbarSide.Bottom }, TaskbarSide.Current());
            var areas = new List<Rectangle>();
            foreach (var screen in Screen.AllScreens)
            {
                var bounds = screen.Bounds;
                var scale = Math.Max(1d, DpiHelper.GetScreenDpi(new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2)) / 96d);
                int Size(int side, int limit) => excluded[side] > 0 || side == taskbar ? 0 : Math.Min(limit / 3, (int)Math.Round(sizes[side] * scale));
                int left = Size(0, bounds.Width), top = Size(1, bounds.Height), right = Size(2, bounds.Width), bottom = Size(3, bounds.Height);
                if (left > 0) areas.Add(new Rectangle(bounds.Left, bounds.Top, left, bounds.Height));
                if (top > 0) areas.Add(new Rectangle(bounds.Left, bounds.Top, bounds.Width, top));
                if (right > 0) areas.Add(new Rectangle(bounds.Right - right, bounds.Top, right, bounds.Height));
                if (bottom > 0) areas.Add(new Rectangle(bounds.Left, bounds.Bottom - bottom, bounds.Width, bottom));
            }
            return areas.ToArray();
        }

        /// <summary>Two strips overlap in a corner, so all of them have to step aside.</summary>
        private void LetTapThrough(Point point)
        {
            foreach (var window in _windows)
                window.LetTapThrough(point);
        }

        private void Clear()
        {
            foreach (var window in _windows)
                window.Dispose();
            _windows.Clear();
            _layout = Array.Empty<Rectangle>();
            _activeAreas = Array.Empty<Rectangle>();
        }

        public void Dispose()
        {
            _timer.Dispose();
            Clear();
        }

        internal sealed class ShieldWindow : Form
        {
            private const int WS_EX_TRANSPARENT = 0x20;
            private const int WS_EX_TOOLWINDOW = 0x80;
            private const int WS_EX_TOPMOST = 0x8;
            private const int WS_EX_LAYERED = 0x80000;
            private const int WS_EX_NOACTIVATE = 0x08000000;
            private const int GWL_EXSTYLE = -20;
            private const int WM_MOUSEACTIVATE = 0x21;
            private const int WM_MOUSEMOVE = 0x200;
            private const int WM_MOUSELAST = 0x20E;
            private const int WM_POINTERUPDATE = 0x245;
            private const int WM_POINTERDOWN = 0x246;
            private const int WM_POINTERUP = 0x247;
            private const int WM_POINTERACTIVATE = 0x24B;
            private const int WM_POINTERCAPTURECHANGED = 0x24C;
            private const int PointerCanceled = 0x8000;
            private const int MA_NOACTIVATE = 3;
            private const int PT_TOUCH = 2;
            private const int CURSOR_SHOWING = 1;
            private const int PenPassThroughMilliseconds = 1500;
            private const int TapPassThroughMilliseconds = 150;
            // Hit testing needs a layered window that is not entirely transparent.
            private const double Invisible = 1d / 255;

            private readonly Rectangle _area;
            private bool _passThrough;
            private readonly TouchTapTracker _taps = new TouchTapTracker();
            private readonly Action<Point> _letTapThrough;
            private long _passThroughUntil;

            public ShieldWindow(Rectangle area, Action<Point> letTapThrough = null)
            {
                _letTapThrough = letTapThrough ?? LetTapThrough;
                _area = area;
                AutoScaleMode = AutoScaleMode.None;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                MinimumSize = new Size(1, 1);
                BackColor = Color.Black;
                Opacity = Invisible;
                Bounds = area;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var parameters = base.CreateParams;
                    parameters.ExStyle |= WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
                    return parameters;
                }
            }

            public void Refresh(bool preview)
            {
                if (!Visible)
                    Show();
                var color = preview ? Color.DodgerBlue : Color.Black;
                if (BackColor != color)
                {
                    BackColor = color;
                    Opacity = preview ? 0.4 : Invisible;
                }
                // The taskbar is topmost as well and may have moved above.
                NativeMethods.SetWindowPos(Handle, new IntPtr(-1), _area.X, _area.Y, _area.Width, _area.Height,
                    NativeMethods.SWP.SWP_NOACTIVATE | NativeMethods.SWP.SWP_NOOWNERZORDER);
            }

            public void LetTapThrough(Point point)
            {
                if (_area.Contains(point) && IsHandleCreated)
                    PassThroughFor(TapPassThroughMilliseconds);
            }

            private void PassThroughFor(int milliseconds)
            {
                _passThroughUntil = Math.Max(_passThroughUntil, Environment.TickCount64 + milliseconds);
                SetPassThrough(true);
            }

            private void TrackTap(ref Message message)
            {
                var id = (uint)(message.WParam.ToInt64() & 0xffff);
                var flags = (message.WParam.ToInt64() >> 16) & 0xffff;
                var point = new Point((short)(message.LParam.ToInt64() & 0xffff), (short)((message.LParam.ToInt64() >> 16) & 0xffff));
                switch (message.Msg)
                {
                    case WM_POINTERDOWN:
                        // A handed-on tap must never be handed on again.
                        if (!_passThrough)
                            _taps.Down(id, point, Environment.TickCount64,
                                TouchScreenEdgeRecognizer.MaxTapTravel * Math.Max(1d, DpiHelper.GetScreenDpi(point) / 96d));
                        break;
                    case WM_POINTERUPDATE:
                        _taps.Move(id, point);
                        break;
                    case WM_POINTERUP when (flags & PointerCanceled) != 0:
                        _taps.Cancel(id);
                        break;
                    case WM_POINTERUP:
                        var tap = _taps.Up(id, point, Environment.TickCount64, out var start);
                        if (tap != TouchTap.None)
                            TouchTapReplay.Send(start, tap == TouchTap.LongPress, () => _letTapThrough(start));
                        break;
                }
            }

            /// <summary>Catches touch again once a tap, the mouse or the pen has passed.</summary>
            public void RefreshPassThrough()
            {
                if (!_passThrough || Environment.TickCount64 < _passThroughUntil)
                    return;
                var cursor = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
                // Windows hides the cursor while the screen is being touched.
                var mouseInside = GetCursorInfo(ref cursor) && cursor.Flags == CURSOR_SHOWING && _area.Contains(cursor.Position);
                if (!mouseInside)
                    SetPassThrough(false);
            }

            private void SetPassThrough(bool value)
            {
                if (_passThrough == value)
                    return;
                _passThrough = value;
                var style = GetWindowLong(Handle, GWL_EXSTYLE);
                SetWindowLong(Handle, GWL_EXSTYLE, value ? style | WS_EX_TRANSPARENT : style & ~WS_EX_TRANSPARENT);
            }

            protected override void WndProc(ref Message message)
            {
                switch (message.Msg)
                {
                    case WM_POINTERDOWN:
                    case WM_POINTERUPDATE:
                    case WM_POINTERUP:
                        if (GetPointerType((uint)(message.WParam.ToInt64() & 0xffff), out var type) && type != PT_TOUCH)
                            PassThroughFor(PenPassThroughMilliseconds);
                        else
                            TrackTap(ref message);
                        // Not forwarding the message also keeps Windows from
                        // turning the touch into mouse input.
                        message.Result = IntPtr.Zero;
                        return;
                    case WM_POINTERCAPTURECHANGED:
                        _taps.Cancel((uint)(message.WParam.ToInt64() & 0xffff));
                        break;
                    case WM_POINTERACTIVATE:
                    case WM_MOUSEACTIVATE:
                        message.Result = new IntPtr(MA_NOACTIVATE);
                        return;
                }
                if (message.Msg >= WM_MOUSEMOVE && message.Msg <= WM_MOUSELAST)
                {
                    SetPassThrough(true);
                    return;
                }
                base.WndProc(ref message);
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct CursorInfo
            {
                public int Size;
                public int Flags;
                public IntPtr Cursor;
                public Point Position;
            }

            [DllImport("user32.dll")]
            private static extern bool GetCursorInfo(ref CursorInfo info);

            [DllImport("user32.dll")]
            private static extern bool GetPointerType(uint pointerId, out int pointerType);

            [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
            private static extern int GetWindowLong(IntPtr window, int index);

            [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
            private static extern int SetWindowLong(IntPtr window, int index, int value);
        }
    }
}
