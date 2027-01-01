namespace RootTownWeather;

/// <summary>What time it is in the towns that have day and night. It follows from the world's clock alone, so it is the same for everyone.</summary>
public readonly record struct Hour(float Night, float Gold, bool Evening, double SinceSunrise, long Day)
{
    /// <summary>Day and night last an hour each, dusk and dawn 30 minutes on top. 3 hours in all, as the fireworks at New Year: the night begins with each of their shows, at 12, 3, 6 and 9 o'clock US Eastern.</summary>
    public const double Light = 3600, Between = 1800, Whole = 2 * (Light + Between);
    /// <summary>When the sun comes up, in seconds after a full three hours of the world's clock.</summary>
    public const double Sunrise = 1800;
    /// <summary>Noon is the middle of the day.</summary>
    public const double Noon = Light / 2;

    /// <summary>Night is 0 by day and 1 at night. Gold is how red the sky is: 1 in the middle of dusk and of dawn. Evening tells dusk from dawn.</summary>
    public static Hour At(double time)
    {
        var day = (long)Math.Floor((time - Sunrise) / Whole);
        var t = time - Sunrise - day * Whole;                                      // since the sun was up
        var (dusk, dawn) = ((float)Math.Clamp((t - Light) / Between, 0, 1), (float)Math.Clamp((t - 2 * Light - Between) / Between, 0, 1));
        static float Soft(float x) => x * x * (3 - 2 * x);
        return new(Soft(dusk) - Soft(dawn), MathF.Sin(MathF.PI * (dusk < 1 ? dusk : dawn)), t < 2 * Light, t, day);
    }

    /// <summary>A moment like it, for the setting that keeps one time of day: 1 = day, 2 = dusk, 3 = night, 4 = dawn.</summary>
    public static Hour Kept(int which, long day) => which switch { 1 => new(0, 0, true, Noon, day), 2 => new(0.45f, 1, true, Light + 800, day), 3 => new(1, 0, true, Light + Between + Light / 2, day), _ => new(0.45f, 1, false, Whole - 800, day) };

    /// <summary>One night in ten has an aurora, the same nights in Dun Loireag and in Fort Ouph, which floats above it.</summary>
    public static bool Aurora(long day) => Weather.Mix(day, 51) % 10 == 0;
}
