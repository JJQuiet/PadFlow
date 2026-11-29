namespace PadFlow;

internal enum GestureAction { Pointer, Scroll, Glide }

internal static class GestureAngles
{
    internal const int Count = 360;
    internal static bool Valid(string? map) => map is { Length: Count } && map.All(c => c is 'P' or 'S' or 'G');
    internal static int Direction(double x, double y) => ((int)Math.Floor(Math.Atan2(y, x) * 180 / Math.PI + 0.5) + 360) % 360;
    internal static GestureAction Classify(double x, double y, string? map, int scrollAngle, int glideAngle)
    {
        if (Valid(map)) return map![Direction(x, y)] switch
        {
            'S' => GestureAction.Scroll, 'G' => GestureAction.Glide, _ => GestureAction.Pointer
        };
        return Classify(x, y, scrollAngle, glideAngle);
    }

    // ScrollStrip measures displacement from touchdown in touchpad-height units.
    // Keep a shallow start undecided so it can still turn vertical.
    internal static GestureAction? DecideStart(double dx, double dy, string? customMap, int scrollAngle, int glideAngle)
    {
        double along = Math.Abs(dy);
        double across = Math.Abs(dx);
        double distance = Math.Max(along, across);
        if (distance < 0.01) return null;
        var action = customMap == null
            ? (scrollAngle > 0 && across <= along * Math.Tan(scrollAngle * Math.PI / 180)
                ? GestureAction.Scroll : Classify(dx, dy, 0, glideAngle))
            : Classify(dx, dy, customMap, scrollAngle, glideAngle);
        if (action != GestureAction.Scroll && distance < 0.04) return null;
        return action;
    }

    internal static string DefaultMap(int scrollAngle, int glideAngle) =>
        new string(Enumerable.Range(0, Count).Select(degrees =>
        {
            double radians = degrees * Math.PI / 180;
            return Classify(Math.Cos(radians), Math.Sin(radians), scrollAngle, glideAngle) switch
            {
                GestureAction.Scroll => 'S', GestureAction.Glide => 'G', _ => 'P'
            };
        }).ToArray());

    internal static GestureAction Classify(double x, double y, int scrollAngle, int glideAngle)
    {
        double fromHorizontal = Math.Atan2(Math.Abs(y), Math.Abs(x)) * 180 / Math.PI;
        if (scrollAngle > 0 && 90 - fromHorizontal <= scrollAngle) return GestureAction.Scroll;
        if (glideAngle > 0 && fromHorizontal <= glideAngle) return GestureAction.Glide;
        return GestureAction.Pointer;
    }
}
