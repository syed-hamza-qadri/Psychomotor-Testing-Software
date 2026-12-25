namespace ZbaReview;

// Design canvas units; identical motion for keyboard and console events.
internal static class MarkerMotion
{
    internal const double HoldDelaySeconds = 0.25;
    internal const double TapUnits = 2;
    internal const double UnitsPerSecond = 75;
    internal static double Tap(double position,int direction,double limit)
        => Math.Clamp(position+direction*TapUnits,-limit,limit);
    internal static double Hold(double position,int direction,double limit,double elapsedSincePress,double frameSeconds)
    {
        // No motion during the initial tap, and no jump after a stalled frame.
        double dt=Math.Clamp(Math.Min(frameSeconds,elapsedSincePress-HoldDelaySeconds),0,0.05);
        return Math.Clamp(position+direction*UnitsPerSecond*dt,-limit,limit);
    }
}
