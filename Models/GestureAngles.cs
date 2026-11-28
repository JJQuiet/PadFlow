namespace PadFlow;

internal enum GestureAction { Pointer, Scroll, Glide }

internal static class GestureAngles
{
    internal static GestureAction Classify(double x, double y, int scrollAngle, int glideAngle)
    {
        double fromHorizontal = Math.Atan2(Math.Abs(y), Math.Abs(x)) * 180 / Math.PI;
        if (scrollAngle > 0 && 90 - fromHorizontal <= scrollAngle) return GestureAction.Scroll;
        if (glideAngle > 0 && fromHorizontal <= glideAngle) return GestureAction.Glide;
        return GestureAction.Pointer;
    }
}
