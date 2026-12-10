using System;
using System.Windows;
using System.Windows.Media;

namespace MPAD;

// The housing and its lighting are drawn behind standard, accessible WPF buttons.
sealed class DeviceScene : FrameworkElement
{
    static readonly Brush CyanWash = Wash(Color.FromArgb(126, 28, 132, 233));
    static readonly Brush VioletWash = Wash(Color.FromArgb(110, 96, 59, 230));
    static readonly Brush GroundShadow = Wash(Color.FromArgb(235, 0, 0, 5));
    static readonly Brush BodyDepth = Studio.Gradient("#24375A", "#070B17", 90);
    static readonly Brush BodyFace = Studio.Gradient("#34455F", "#0E1424", 69);
    static readonly Brush Bevel = Studio.Gradient("#5C7B9C", "#1A2945", 75);
    static readonly Brush Screen = Studio.Gradient("#03070D", "#091D2A", 67);
    static readonly Brush ScreenRim = Studio.Gradient("#070C17", "#466480", 72);
    static readonly Brush Underlight = Wash(Color.FromArgb(191, 44, 153, 255));
    static readonly Pen GridLine = new(Studio.Ink("#215278"), 1);
    static readonly Brush FloorMask = new LinearGradientBrush(new GradientStopCollection
    {
        new(Colors.Transparent, 0), new(Colors.Black, .2),
        new(Colors.Black, .8), new(Colors.Transparent, 1)
    }, 0);
    static readonly Pen ShellEdge = new(Bevel, 1.5);
    static readonly Pen ScreenEdge = new(ScreenRim, 1.3);
    static readonly Pen DialEdge = new(Studio.Gradient("#263B58", "#607691", 90), 1.4);
    static readonly Brush DialWell = Studio.Gradient("#050914", "#182D46", 90);
    static readonly Brush KeyWell = Studio.Ink("#070C17");

    public DeviceScene() => IsHitTestVisible = false;

    internal static Rect Key(int index) => new(316 + index % 3 * 120, 87 + index / 3 * 91, 104, 71);
    internal static Point Dial(int index) => new(368 + 120 * index, 301);

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawEllipse(CyanWash, null, new Point(345, 214), 378, 200);
        dc.DrawEllipse(VioletWash, null, new Point(597, 194), 190, 160);
        DrawFloor(dc);
        dc.DrawEllipse(GroundShadow, null, new Point(371, 370), 360, 43);
        dc.DrawEllipse(Underlight, null, new Point(379, 359), 319, 18);

        dc.DrawRoundedRectangle(BodyDepth, ShellEdge, new Rect(41, 62, 665, 302), 30, 30);
        dc.DrawRoundedRectangle(BodyFace, ShellEdge, new Rect(41, 58, 665, 288), 28, 28);
        dc.DrawRoundedRectangle(Screen, ScreenEdge, new Rect(68, 84, 220, 236), 16, 16);
        dc.PushClip(new RectangleGeometry(new Rect(69, 85, 218, 234), 15, 15));
        dc.DrawEllipse(CyanWash, null, new Point(97, 105), 168, 115);
        dc.Pop();

        for (int i = 0; i < 6; i++)
        {
            var socket = Key(i);
            socket.Inflate(4, 4);
            socket.Offset(0, 2);
            dc.DrawRoundedRectangle(KeyWell, null, socket, 14, 14);
        }
        for (int i = 0; i < 3; i++)
            dc.DrawEllipse(DialWell, DialEdge, Dial(i), 34, 34);
    }

    static void DrawFloor(DrawingContext dc)
    {
        dc.PushClip(new RectangleGeometry(new Rect(0, 257, 750, 155)));
        dc.PushOpacity(0.75);
        dc.PushOpacityMask(FloorMask);
        for (int i = -10; i <= 10; i++)
            dc.DrawLine(GridLine, new Point(375 + i * 18, 226), new Point(375 + i * 99, 423));
        foreach (int y in new[] { 284, 308, 339, 376, 418 })
            dc.DrawLine(GridLine, new Point(0, y), new Point(750, y));
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    static Brush Wash(Color color) => new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B));
}
