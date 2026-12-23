using GestureSign.Common.Log;
using GestureSign.Daemon.Native;
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace GestureSign.Daemon.Filtration
{
    /// <summary>
    /// Repeats a tap that a shield window has received, so that it reaches the
    /// application underneath. Injected touch does not show up in the raw input
    /// gestures are read from.
    /// </summary>
    internal static class TouchTapReplay
    {
        private const int TapMilliseconds = 30;
        private const uint MouseMove = 0x1, LeftDown = 0x2, LeftUp = 0x4, RightDown = 0x8, RightUp = 0x10,
            VirtualDesktop = 0x4000, Absolute = 0x8000;

        private static bool? _canInject;
        private static Task _last = Task.CompletedTask;

        /// <summary>Taps are repeated one after another. Call on the UI thread.</summary>
        public static void Send(Point point, bool longPress, Action beforeSend)
            => _last = SendAfter(_last, point, longPress, beforeSend);

        private static async Task SendAfter(Task previous, Point point, bool longPress, Action beforeSend)
        {
            await previous;
            try
            {
                beforeSend();
                if (longPress)
                {
                    // Pressing and holding opens the context menu.
                    Click(point, RightDown, RightUp);
                    return;
                }

                _canInject ??= NativeMethods.InitializeTouchInjection(1, TOUCH_FEEDBACK.NONE);
                if (_canInject != true ||
                    !Inject(point, POINTER_FLAGS.DOWN | POINTER_FLAGS.INRANGE | POINTER_FLAGS.INCONTACT))
                {
                    Logging.LogMessage($"TouchScreen edge tap sent as a click. Error={Marshal.GetLastWin32Error()}");
                    Click(point, LeftDown, LeftUp);
                    return;
                }
                await Task.Delay(TapMilliseconds);
                Inject(point, POINTER_FLAGS.UP);
            }
            catch (Exception ex)
            {
                Logging.LogException(ex);
            }
        }

        private static bool Inject(Point point, POINTER_FLAGS flags)
            => NativeMethods.InjectTouchInput(1, new[]
            {
                new POINTER_TOUCH_INFO
                {
                    PointerInfo = new POINTER_INFO
                    {
                        pointerType = POINTER_INPUT_TYPE.TOUCH,
                        PointerFlags = flags,
                        PtPixelLocation = new POINT { X = point.X, Y = point.Y }
                    }
                }
            });

        private static void Click(Point point, uint down, uint up)
        {
            var desktop = System.Windows.Forms.SystemInformation.VirtualScreen;
            var x = (int)Math.Ceiling((point.X - desktop.Left) * 65536d / desktop.Width);
            var y = (int)Math.Ceiling((point.Y - desktop.Top) * 65536d / desktop.Height);
            mouse_event(MouseMove | Absolute | VirtualDesktop, x, y, 0, IntPtr.Zero);
            mouse_event(down, 0, 0, 0, IntPtr.Zero);
            mouse_event(up, 0, 0, 0, IntPtr.Zero);
        }

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint flags, int x, int y, uint data, IntPtr extra);
    }
}
