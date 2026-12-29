using System;

namespace Headroom
{
    static class TaskbarSlotsTests
    {
        static readonly Span Bar = new Span(0, 1000);

        public static void Run()
        {
            Expect(692, 100, "next to the notification area", new Span(0, 300), new Span(800, 1000));
            Expect(292, 500, "exact fit", new Span(0, 272), new Span(800, 1000));
            Expect(null, 501, "one pixel too wide", new Span(0, 272), new Span(800, 1000));
            Expect(92, 100, "left gap of a centered taskbar", new Span(200, 700), new Span(740, 1000));
            Expect(492, 100, "skips a widget beside the notification area", new Span(0, 300), new Span(600, 795), new Span(800, 1000));
            Expect(592, 100, "nested spans", new Span(700, 1000), new Span(750, 760), new Span(0, 200));
            Expect(null, 100, "full taskbar", new Span(0, 1000));
            Console.WriteLine("TaskbarSlotsTests: passed");
        }

        static void Expect(int? expected, int width, string label, params Span[] occupied)
        {
            int left;
            bool found = TaskbarSlots.TryFind(Bar, occupied, width, 20, 8, out left);
            if (found != expected.HasValue || (found && left != expected.Value))
                throw new InvalidOperationException(label + ": expected " + expected + ", got " + (found ? left.ToString() : "none"));
        }
    }
}
