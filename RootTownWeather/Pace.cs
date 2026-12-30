namespace RootTownWeather;

/// <summary>
/// The time by which things fall and fly. It goes on by the same amount with each of the game's steps, however unevenly the addon is asked in between,
/// or they would stutter. How long a step is, is measured. It never strays far from the clock, as everyone has to see the same sky.
/// </summary>
public sealed class Pace
{
    private double _time, _step = 1 / 30.0, _since, _last = double.NegativeInfinity;
    private uint _count, _from;

    /// <summary>The time at this step of the game, and how long the step up to it is. now: seconds since 1970.</summary>
    public (double Time, double Step) At(uint count, double now)
    {
        var more = unchecked(count - _count);
        if (now - _last is > 0.5 or < 0 || more > 30 || Math.Abs(now - _time) > 1)   // the town wasn't drawn meanwhile
        {
            (_time, _count, _last, _from, _since) = (now, count, now, count, now);
            _even = false;
            return (_time, _step);
        }
        if (now - _since >= (_even ? 3 : 0.5))
        {
            var steps = unchecked(count - _from);
            var first = !_even;
            if (steps > 0) (_step, _even) = (Steady((now - _since) / steps), true);
            (_from, _since) = (count, now);
            if (first && Math.Abs(now - _time) > 0.1) (_time, more) = (now, 0);    // the steps were not as long as thought: once, half a second after arriving
        }
        // a little faster or slower than measured, until it is the clock's time again; too little to be seen
        var step = _step * (1 + Math.Clamp((now - _time) * 0.2, -0.03, 0.03));
        _time += step * more;
        (_count, _last) = (count, now);
        return (_time, step);
    }
    private bool _even;

    // The game means to make 30 steps a second (or 60); what is measured is always a little off, and a rate that wavers would show
    private static double Steady(double step)
    {
        foreach (var rate in new[] { 30, 60 })
            if (Math.Abs(step * rate - 1) < 0.12) return 1.0 / rate;
        return Math.Clamp(step, 1 / 120.0, 1 / 10.0);
    }
}
