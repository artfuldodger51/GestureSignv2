using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using GestureSign.Daemon.Filtration;
using GestureSign.Daemon.Native;

// Injects real touch and mouse input over a real shield window. The window
// underneath stands for any application.
internal static class Program
{
    private static int _checks;

    [STAThread]
    private static void Main()
    {
        using var app = new AppWindow();
        app.Show();
        Pump(400);
        var area = new Rectangle(app.Left, app.Top, app.Width, 60);
        var covered = new Point(app.Left + 200, app.Top + 30);
        var open = new Point(app.Left + 200, app.Top + 200);
        Cursor.Position = new Point(app.Right + 50, app.Bottom + 50);
        using var shield = new TouchScreenEdgeShield.ShieldWindow(area);
        shield.Refresh(false);
        Pump(200);

        Check(WindowFromPoint(covered) == shield.Handle, "the shield receives input over its area");
        Check(WindowFromPoint(open) == app.Handle, "the rest of the application stays reachable");
        Check(shield.Bounds == area, "the shield covers exactly the chosen area");
        Check(GetForegroundWindow() != shield.Handle, "showing the shield does not take the focus");

        if (!NativeMethods.InitializeTouchInjection(1, TOUCH_FEEDBACK.NONE))
            throw new Exception("Touch injection is unavailable: " + Marshal.GetLastWin32Error());

        Swipe(open, new Point(open.X + 100, open.Y));
        Check(app.TouchMessages > 0, "control: an ordinary touch reaches the application");
        app.Reset();
        Cursor.Position = new Point(app.Right + 50, app.Bottom + 50);
        Pump(100);
        shield.RefreshPassThrough();
        Swipe(covered, open);
        Check(app.TouchMessages == 0 && app.MouseMessages == 0, "a swipe from the shield never reaches the application, even after leaving the area");
        Check(WindowFromPoint(covered) == shield.Handle, "the shield is ready for the next touch");

        app.Reset();
        Swipe(covered, new Point(covered.X + 3, covered.Y + 2));
        Check(app.TouchDowns == 1 && app.TouchUps == 1, $"a tap on the shield reaches the application exactly once ({app.TouchDowns}/{app.TouchUps})");
        Check(app.LastTouch == covered, "the tap arrives where the finger was");
        Check(app.Clicks == 1, "the tap presses what is underneath");
        shield.RefreshPassThrough();
        Check(WindowFromPoint(covered) == shield.Handle, "swipes are caught again after a tap");
        app.Reset();
        Swipe(covered, open);
        Check(app.TouchMessages == 0 && app.MouseMessages == 0, "a swipe after a tap stays away from the application");
        app.Reset();
        Swipe(covered, covered, 900);
        Check(app.RightClicks == 1 && app.Clicks == 0, "press and hold opens the context menu");
        MouseMoveTo(new Point(app.Left + 300, app.Bottom - 20));
        Pump(100);
        shield.RefreshPassThrough();

        app.Reset();
        MouseMoveTo(covered);
        Pump(100);
        mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
        Pump(200);
        Check(app.Clicks == 1, "a mouse click passes through to the application");
        shield.RefreshPassThrough();
        Check(WindowFromPoint(covered) == app.Handle, "the mouse keeps passing through while it stays there");
        MouseMoveTo(new Point(app.Left + 300, app.Bottom - 20));
        Pump(100);
        shield.RefreshPassThrough();
        Check(WindowFromPoint(covered) == shield.Handle, "touch is caught again after the mouse has left");
        Console.WriteLine($"PASS: {_checks} swipe-only screen edge checks with real input.");
    }

    private static void Swipe(Point from, Point to, int holdMilliseconds = 0)
    {
        Inject(from, POINTER_FLAGS.DOWN | POINTER_FLAGS.INRANGE | POINTER_FLAGS.INCONTACT);
        for (var held = 0; held < holdMilliseconds; held += 50)
        {
            Inject(from, POINTER_FLAGS.UPDATE | POINTER_FLAGS.INRANGE | POINTER_FLAGS.INCONTACT);
            Pump(30);
        }
        for (var step = 1; step <= 10; step++)
            Inject(new Point(from.X + (to.X - from.X) * step / 10, from.Y + (to.Y - from.Y) * step / 10),
                POINTER_FLAGS.UPDATE | POINTER_FLAGS.INRANGE | POINTER_FLAGS.INCONTACT);
        Inject(to, POINTER_FLAGS.UP);
        Pump(300);
    }

    private static void Inject(Point point, POINTER_FLAGS flags)
    {
        var contact = new POINTER_TOUCH_INFO
        {
            TouchFlags = TOUCH_FLAGS.NONE,
            PointerInfo = new POINTER_INFO { pointerType = POINTER_INPUT_TYPE.TOUCH, PointerFlags = flags, PtPixelLocation = new POINT { X = point.X, Y = point.Y } }
        };
        if (!NativeMethods.InjectTouchInput(1, new[] { contact }))
            throw new Exception("Touch injection failed: " + Marshal.GetLastWin32Error());
        Pump(20);
    }

    private static void MouseMoveTo(Point point)
    {
        var screen = SystemInformation.PrimaryMonitorSize;
        mouse_event(0x8001, (int)Math.Ceiling(point.X * 65536d / screen.Width), (int)Math.Ceiling(point.Y * 65536d / screen.Height), 0, IntPtr.Zero);
    }

    private static void Pump(int milliseconds)
    {
        for (var watch = Stopwatch.StartNew(); watch.ElapsedMilliseconds < milliseconds; Thread.Sleep(5))
            Application.DoEvents();
    }

    private static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        _checks++;
    }

    private sealed class AppWindow : Form
    {
        public int TouchMessages, TouchDowns, TouchUps, MouseMessages, Clicks, RightClicks;
        public Point LastTouch;

        public AppWindow()
        {
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            Bounds = new Rectangle(100, 100, 500, 400);
            TopMost = true;
        }

        public void Reset() => TouchMessages = TouchDowns = TouchUps = MouseMessages = Clicks = RightClicks = 0;

        protected override void WndProc(ref Message message)
        {
            if (message.Msg is 0x0245 or 0x0246 or 0x0247) TouchMessages++;
            if (message.Msg is >= 0x0200 and <= 0x020E) MouseMessages++;
            if (message.Msg == 0x0246)
            {
                TouchDowns++;
                LastTouch = new Point((short)message.LParam.ToInt64(), (short)(message.LParam.ToInt64() >> 16));
            }
            if (message.Msg == 0x0247) TouchUps++;
            if (message.Msg == 0x0202) Clicks++;
            if (message.Msg == 0x0205) RightClicks++;
            base.WndProc(ref message);
        }
    }

    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern void mouse_event(int flags, int x, int y, int data, IntPtr extra);
}
