using System.Windows;
using System.Windows.Input;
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
    private static readonly System.Windows.Media.Pen Boundary = new System.Windows.Media.Pen(Ink, 1);
    private int? _start;
    private int _end;
    public char PaintKind { get; set; } = 'S';
    public string Selection => _start is int start
        ? $"{start}° → {_end}°（{(_end - start + 360) % 360 + 1}°）"
        : "拖动圆盘划定角度";
    public event EventHandler? SelectionChanged;

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        if (DataContext is not AppSettings settings) return;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        double radius = Math.Min(center.X, center.Y) - 7;
        if (radius <= 0) return;
        drawing.DrawEllipse(Pointer, null, center, radius, radius);
        string map = GestureAngles.Valid(settings.DirectionMap) ? settings.DirectionMap! :
            GestureAngles.DefaultMap(settings.AngleDegrees, settings.GlideAngleDegrees);
        int start = 0;
        for (int degrees = 1; degrees <= 360; degrees++)
        {
            if (degrees != 360 && map[degrees] == map[start]) continue;
            if (map[start] != 'P') DrawSector(start, degrees, map[start] == 'S' ? Scroll : Glide);
            start = degrees;
        }
        drawing.DrawEllipse(null, Boundary, center, radius, radius);
        foreach (int direction in new[] { 0, 90, 180, 270 })
            drawing.DrawLine(Boundary, At(direction, radius - 12), At(direction));
        drawing.DrawEllipse(Ink, null, center, 3, 3);

        Point At(double degrees, double? length = null)
        {
            double radians = degrees * Math.PI / 180;
            double distance = length ?? radius;
            return new Point(center.X + distance * Math.Cos(radians), center.Y + distance * Math.Sin(radians));
        }
        void DrawSector(int first, int last, System.Windows.Media.Brush fill)
        {
            var geometry = new StreamGeometry();
            using var path = geometry.Open();
            path.BeginFigure(center, true, true);
            path.LineTo(At(first), true, false);
            path.ArcTo(At(last), new System.Windows.Size(radius, radius), 0, last - first > 180,
                SweepDirection.Clockwise, true, false);
            drawing.DrawGeometry(fill, null, geometry);
        }
    }

    private int? Angle(Point position)
    {
        double x = position.X - ActualWidth / 2;
        double y = position.Y - ActualHeight / 2;
        double radius = Math.Min(ActualWidth, ActualHeight) / 2 - 7;
        if (x * x + y * y > radius * radius || x * x + y * y < 16 * 16) return null;
        return GestureAngles.Direction(x, y);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Angle(e.GetPosition(this)) is not int angle || !CaptureMouse()) return;
        _start = _end = angle;
        Apply();
        e.Handled = true;
    }
    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        if (!IsMouseCaptured || _start == null || Angle(e.GetPosition(this)) is not int angle) return;
        _end = angle;
        Apply();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        if (Angle(e.GetPosition(this)) is int angle) _end = angle;
        Apply();
        ReleaseMouseCapture();
        e.Handled = true;
    }
    private void Apply()
    {
        if (_start is not int start || DataContext is not AppSettings settings) return;
        var map = (GestureAngles.Valid(settings.DirectionMap) ? settings.DirectionMap! :
            GestureAngles.DefaultMap(settings.AngleDegrees, settings.GlideAngleDegrees)).ToCharArray();
        for (int i = start; ; i = (i + 1) % 360)
        {
            map[i] = PaintKind;
            if (i == _end) break;
        }
        settings.DirectionMap = new string(map);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }
    private static SolidColorBrush Brush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
