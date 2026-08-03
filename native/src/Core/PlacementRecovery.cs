// SPDX-License-Identifier: MPL-2.0
using System;

namespace TheNotepad.Core
{
    public sealed class DesktopBounds
    {
        public DesktopBounds(double left, double top, double width, double height)
        {
            Left = left;
            Top = top;
            Width = Math.Max(1, width);
            Height = Math.Max(1, height);
        }

        public double Left { get; private set; }
        public double Top { get; private set; }
        public double Width { get; private set; }
        public double Height { get; private set; }
        public double Right { get { return Left + Width; } }
        public double Bottom { get { return Top + Height; } }
    }

    public static class PlacementRecovery
    {
        public static void ClampToVisibleDesktop(NoteDocument note, DesktopBounds desktop)
        {
            if (note == null)
            {
                throw new ArgumentNullException("note");
            }

            if (desktop == null)
            {
                throw new ArgumentNullException("desktop");
            }

            double width = Math.Max(220, Math.Min(note.Width, desktop.Width));
            double height = Math.Max(160, Math.Min(note.Height, desktop.Height));
            double maxLeft = Math.Max(desktop.Left, desktop.Right - width);
            double maxTop = Math.Max(desktop.Top, desktop.Bottom - height);

            note.Width = width;
            note.Height = height;
            note.Left = Math.Max(desktop.Left, Math.Min(note.Left, maxLeft));
            note.Top = Math.Max(desktop.Top, Math.Min(note.Top, maxTop));
        }
    }
}
