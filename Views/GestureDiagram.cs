using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;
using Color = System.Windows.Media.Color;

namespace PadFlow;

public sealed class GestureDiagram : FrameworkElement
{
    private static readonly SolidColorBrush Pointer = Brush(0xE5, 0xE9, 0xEF);
    private static readonly SolidColorBrush Scroll = Brush(0x85, 0xC6, 0xB6);
    private static readonly SolidColorBrush Glide = Brush(0xA5, 0xB9, 0xEF);
    private static readonly SolidColorBrush Ink = Brush(0x41, 0x4B, 0x5D);

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        if (DataContext is not AppSettings settings) return;

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        double radius = Math.Min(center.X, center.Y) - 5;
        if (radius <= 0) return;
        drawing.DrawEllipse(Pointer, null, center, radius, radius);
        int start = 0;
        var action = ActionAt(start);
        for (int degrees = 1; degrees <= 360; degrees++)
        {
            var next = degrees == 360 ? GestureAction.Pointer : ActionAt(degrees);
            if (next == action) continue;
            if (action != GestureAction.Pointer) DrawSector(start, degrees, action);
            start = degrees;
            action = next;
        }

        var pen = new System.Windows.Media.Pen(Ink, 1);
        drawing.DrawEllipse(null, pen, center, radius, radius);
        foreach (int direction in new[] { 0, 90, 180, 270 })
            drawing.DrawLine(pen, At(direction, radius - 12), At(direction));
        drawing.DrawEllipse(Ink, null, center, 3, 3);

        GestureAction ActionAt(int degrees)
        {
            double mid = (degrees + 0.5) * Math.PI / 180;
            return GestureAngles.Classify(Math.Cos(mid), Math.Sin(mid),
                settings.AngleDegrees, settings.GlideAngleDegrees);
        }

        void DrawSector(int start, int end, GestureAction action)
        {
            var sector = new StreamGeometry();
            using (var path = sector.Open())
            {
                path.BeginFigure(center, true, true);
                path.LineTo(At(start), true, false);
                path.ArcTo(At(end), new System.Windows.Size(radius, radius), 0,
                    false, SweepDirection.Clockwise, true, false);
            }
            drawing.DrawGeometry(action == GestureAction.Scroll ? Scroll : Glide, null, sector);
        }

        Point At(double degrees, double? length = null)
        {
            double radians = degrees * Math.PI / 180;
            double distance = length ?? radius;
            return new Point(center.X + distance * Math.Cos(radians), center.Y + distance * Math.Sin(radians));
        }
    }

    private static SolidColorBrush Brush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
