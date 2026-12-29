using System;
using System.Collections.Generic;
using System.Linq;

namespace Headroom
{
    // A horizontal span on the taskbar, in physical pixels.
    struct Span
    {
        public readonly int Left;
        public readonly int Right;

        public Span(int left, int right)
        {
            Left = left;
            Right = right;
        }
    }

    static class TaskbarSlots
    {
        // Finds the rightmost free position for the given width that keeps both margins to the neighboring spans.
        public static bool TryFind(Span bar, IEnumerable<Span> occupied, int width, int leftMargin, int rightMargin, out int left)
        {
            int edge = bar.Right;
            foreach (var span in occupied.Where(s => s.Right > s.Left).OrderByDescending(s => s.Right))
            {
                if (span.Right < edge && Fits(span.Right, edge, width, leftMargin, rightMargin, out left)) return true;
                edge = Math.Min(edge, span.Left);
            }
            return Fits(bar.Left, edge, width, leftMargin, rightMargin, out left);
        }

        static bool Fits(int gapLeft, int gapRight, int width, int leftMargin, int rightMargin, out int left)
        {
            left = gapRight - rightMargin - width;
            return left >= gapLeft + leftMargin;
        }
    }
}
