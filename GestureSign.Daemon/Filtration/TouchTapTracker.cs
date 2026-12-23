using System;
using System.Collections.Generic;
using System.Drawing;

namespace GestureSign.Daemon.Filtration
{
    public enum TouchTap { None, Tap, LongPress }

    /// <summary>Tells taps from swipes, for each finger on its own.</summary>
    internal sealed class TouchTapTracker
    {
        // The press-and-hold time Windows uses is about this long.
        private const long LongPressMilliseconds = 700;

        private sealed record Contact(Point Start, long Time, double MaxTravel) { public bool Moved; }

        private readonly Dictionary<uint, Contact> _contacts = new Dictionary<uint, Contact>();

        public void Down(uint id, Point point, long time, double maxTravel)
            => _contacts[id] = new Contact(point, time, maxTravel);

        public void Move(uint id, Point point)
        {
            if (!_contacts.TryGetValue(id, out var contact))
                return;
            double dx = point.X - contact.Start.X, dy = point.Y - contact.Start.Y;
            // Coming back to the start does not make a swipe a tap again.
            contact.Moved |= Math.Sqrt(dx * dx + dy * dy) > contact.MaxTravel;
        }

        public TouchTap Up(uint id, Point point, long time, out Point start)
        {
            Move(id, point);
            start = default;
            if (!_contacts.Remove(id, out var contact) || contact.Moved)
                return TouchTap.None;
            start = contact.Start;
            return time - contact.Time >= LongPressMilliseconds ? TouchTap.LongPress : TouchTap.Tap;
        }

        public void Cancel(uint id) => _contacts.Remove(id);
    }
}
