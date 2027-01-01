namespace RootTownWeather;

/// <summary>What the sky can do. Fog and CloudBank don't come any more (Of). Aurora, Rainbow, DiamondDust and Finale (of the fireworks) are not weather of their own: they are worked out on top of it.</summary>
public enum Look { Clear, Meteors, Fog, HugeMoon, RedMoon, Rain, Snow, CloudBank, Storm, Aurora, Rainbow, BigShower, Blizzard, DiamondDust, Wind, Sunbeams, Fireflies, BlueFireflies, BlueMoon, DoubleRainbow, NightClouds, Fireworks, Finale
    , EmberWind, StarRain, GoddessLight, CannonEcho, CodeRain, DeletedData, SquareFireworks, BorrowedSky, Unfinished, MadGrass, PinkFireflies, RainbowFireflies, MilkyWay
}

/// <summary>
/// What the sky does at a moment, worked out from the world's clock alone. So everyone with the addon sees the same at the same time, and
/// nothing has to be sent. Times are seconds since 1970, UTC.
/// </summary>
public static class Weather
{
    /// <summary>How long one weather lasts, and how long it takes to change into the next.</summary>
    public const double Turn = 30 * 60, Change = 75;
    /// <summary>In each stretch of so many seconds a constellation shows up, or none. It stays for Shown seconds.</summary>
    public const double Stretch = 5 * 60, Shown = 80;
    public const int Signs = 6;

    /// <summary>The weather of a turn in a town. There is no fog in any town any more: its turns are clear, so everything else keeps its time.</summary>
    public static Look Of(Town town, long turn)
    {
        if (Show(turn)) return AfterShow(town, turn);
        var look = Usual(town, turn);
        return look is Look.Fog or Look.CloudBank ? Look.Clear : look;
    }

    /// <summary>The twenty minutes between a show and the night's other turn: something under a clear sky, never rain or clouds. Shooting stars over the towns, now and then a big shower,
    /// over Fort Ouph the Milky Way every other time, and in Dun Loireag mostly fireflies under the same sky (InSky).</summary>
    private static Look AfterShow(Town town, long turn)
    {
        var (which, seldom) = ((int)(Mix(turn, 111) % 20), Mix(turn, 110) % 300);
        if (town.Relic) return which < 10 ? Look.StarRain : Look.GoddessLight;
        if (town.Slum) return which < 7 ? Look.SquareFireworks : which < 14 ? Look.BorrowedSky : Look.Unfinished;
        if (Big(turn) && !town.Festive) return Look.BigShower;
        if (Under(town)) return seldom == 0 ? Look.PinkFireflies : seldom == 1 ? Look.RainbowFireflies : which < 10 ? Look.Fireflies : which < 15 ? Look.BlueFireflies : Look.Clear;
        if (Over(town)) return which % 2 == 0 ? Look.Meteors : Look.MilkyWay;
        if (town.Turns == null) return which switch { 0 => Look.HugeMoon, 1 => Look.RedMoon, 2 => Look.BlueMoon, _ => Look.Meteors };
        return Look.Meteors;
    }

    /// <summary>How much there is of a look that is only in the sky, 0 to 1. Dun Loireag lies under the same sky as Fort Ouph, so what is over the one is over the other too, also above fireflies.</summary>
    public static float InSky(Town town, Air air, Look what)
    {
        bool There(Look look, long turn) => look == what || Under(town) && !air.Picked && look is (Look.Clear or Look.Fireflies or Look.BlueFireflies or Look.PinkFireflies or Look.RainbowFireflies) && Of(Towns.FortOuph, turn) == what;
        return (There(air.Now, air.Turn) ? air.Part : 0) + (There(air.Was, air.Turn - 1) ? 1 - air.Part : 0);
    }

    /// <summary>The weather of a turn in a town: how many of 20 turns each one has.</summary>
    private static Look Usual(Town town, long turn)
    {
        if (town.Relic || town.Slum)                                       // always night there
        {
            var left = (int)(Mix(turn, 500) % 20);
            foreach (var (own, many) in town.Turns!) if ((left -= many) < 0) return own;
        }
        if (!town.Festive && Big(turn) && (town.Turns == null || Hour.At((turn + 0.5) * Turn).Night > 0.99f)) return Look.BigShower;
        if (town.Turns == null) return Of(turn);
        var night = Hour.At((turn + 0.5) * Turn).Night;
        // Fort Ouph has no fireflies. Under the clear sky of a night it has shooting stars in two of five turns and the Milky Way in two
        if (Over(town))
            return Of(Towns.DunLoireag, turn) switch
            {
                Look.Clear or Look.Fireflies or Look.BlueFireflies or Look.PinkFireflies or Look.RainbowFireflies => night < 0.99f ? Look.Clear : (Mix(turn, 112) % 5) switch { < 2 => Look.Meteors, < 4 => Look.MilkyWay, _ => Look.Clear },
                var look => look,
            };
        // Of the turns at night one in ten has fireflies and one in ten blue ones; big meteor showers have had one in ten already
        // And one in three hundred has pink ones, one in three hundred some of every colour
        if (Under(town) && night > 0.99f && Mix(turn, 110) % 300 is < 2 and var seldom) return seldom == 0 ? Look.PinkFireflies : Look.RainbowFireflies;
        if (Under(town) && night > 0.99f && Mix(turn, 109) % 9 is < 2 and var kind) return kind == 0 ? Look.Fireflies : Look.BlueFireflies;
        var at = (int)(Mix(turn, 100 + town.Key) % 20);
        foreach (var (look, many) in town.Turns) if ((at -= many) < 0) return look == Look.Sunbeams && night > 0.2f ? Look.Clear : look;
        return Look.Clear;
    }

    /// <summary>Fort Ouph floats above Dun Loireag. So it always has the same weather at the same time, only seen from above: rain and snow lie below it.</summary>
    public static bool Over(Town town) => town.Number == Towns.FortOuph.Number;
    public static bool Under(Town town) => town.Number == Towns.DunLoireag.Number;

    /// <summary>The thunderstorm in the middle of a rain, in seconds since its turn began; null = it only rains, as in two of three. It always rains before it and after it.</summary>
    public static (double From, double To)? Storm(long turn)
    {
        if (Show(turn) || Of(Towns.DunLoireag, turn) != Look.Rain || Mix(turn, 106) % 3 != 0) return null;
        var from = 60 * (6 + 4 * Unit(Mix(turn, 107)));
        return (from, from + 60 * (9 + 5 * Unit(Mix(turn, 108))));
    }

    /// <summary>One in ten of the turns at night has a big meteor shower, over all the towns at once. A night is two whole turns.</summary>
    public static bool Big(long turn) => Mix(turn, 81) % 10 == 0;

    /// <summary>New Year in the server's time (US Eastern, 5 hours behind UTC then): the shows go from midnight as January 1, 2027, begins to the end of January 8, at the same times in all towns.</summary>
    public static readonly long NewYear = (long)((new DateTime(2027, 1, 1, 5, 0, 0) - DateTime.UnixEpoch).TotalSeconds / Turn), NewYearOver = NewYear + (long)(8 * 86400 / Turn);
    /// <summary>A show every three hours. The town goes dark, Dims seconds later the first shell goes up, ShowLasts later it is over, and in Dims seconds the town is as usual again, ten minutes in all.</summary>
    public const double Every = 3 * 3600, Dims = 5, ShowLasts = 590;

    /// <summary>When the very first one goes up.</summary>
    public static readonly double FirstShell = NewYear * Turn + Dims;

    /// <summary>How dark the game itself has made Mac Anu's sky after so many seconds.</summary>
    public static float Dimmed(double since) { var part = (float)Math.Clamp(Math.Min(since, Dims + ShowLasts + Dims - since) / Dims, 0, 1); return part * part * (3 - 2 * part); }

    /// <summary>How far Mac Anu's weather has cleared up for the game's show, by the clock alone: all clear at the full hour, and until a minute after the end, should the server be late.</summary>
    public static float Quiet(double time)
    {
        var turn = (long)Math.Floor(time / Turn);
        var (since, over) = (time - turn * Turn, 2 * Dims + ShowLasts + 60);
        return Show(turn) ? 1 - Soft(since - over) : Show(turn + 1) ? Soft(since - (Turn - Change)) : 0;
    }

    /// <summary>Whether a turn begins with a show.</summary>
    public static bool Show(long turn) => turn >= NewYear && turn < NewYearOver && (turn - NewYear) % (long)(Every / Turn) == 0;

    /// <summary>The start and the end of each show that isn't over yet, one after the other.</summary>
    public static double[] Shows(Town town, double time)
    {
        var all = new List<double>();
        if (town.Fires != null)
            for (var turn = Math.Max(NewYear, (long)Math.Floor(time / Turn)); turn < NewYearOver; turn++)
                if (Show(turn) && turn * Turn + Dims + ShowLasts > time) all.AddRange([turn * Turn, turn * Turn + Dims + ShowLasts]);
        return [.. all];
    }

    /// <summary>Carmina's, in the other turns: of 18 there are 5 clear, 4 meteors, 3 fog (clear by now), 3 clouds, 1 a huge moon, 1 a red one and 1 a blue one.</summary>
    public static Look Of(long turn) => (int)(Mix(turn, 1) % 18) switch { 0 => Look.BlueMoon, 6 or 11 or 15 => Look.NightClouds, < 7 => Look.Clear, < 12 => Look.Meteors, < 16 => Look.Fog, 16 => Look.HugeMoon, _ => Look.RedMoon };

    /// <summary>The weather now, the one it is changing from, and how far that is: 1 = all of the new one.</summary>
    public static (long Turn, Look Now, Look Before, float Part) At(Town town, double time)
    {
        var turn = (long)Math.Floor(time / Turn);
        var since = time - turn * Turn;
        // A show takes the first minutes of its turn: after it comes what goes with a clear sky
        if (town.Fires != null && Show(turn))
        {
            var before = Of(town, turn - 1) is var b && b == Look.MadGrass ? Look.Clear : b;
            return since < Dims + ShowLasts ? (turn, Look.Fireworks, before, Soft(since * Change / Dims)) : (turn, Of(town, turn), Look.Fireworks, Soft((since - Dims - ShowLasts) * Change / Dims));
        }
        if (town.Relic && Lia.Storm(turn) is var (first, last) && since >= first) return since < last ? (turn, Look.Storm, Look.Rain, Soft(since - first)) : (turn, Look.Rain, Look.Storm, Soft(since - last));
        // the Mad Grass doesn't take a whole turn: after the last of them it is clear
        if (town.Slum && Of(town, turn) == Look.MadGrass && since >= Slum.GrassLasts) return (turn, Look.Clear, Look.MadGrass, Soft(since - Slum.GrassLasts));
        if (town.Slum && Of(town, turn - 1) == Look.MadGrass) return (turn, Of(town, turn), Look.Clear, Soft(since));
        if ((Over(town) || Under(town)) && Storm(turn) is var (from, to) && since >= from) return since < to ? (turn, Look.Storm, Look.Rain, Soft(since - from)) : (turn, Look.Rain, Look.Storm, Soft(since - to));
        return (turn, Of(town, turn), Of(town, turn - 1), Soft(since));
    }

    /// <summary>How far the change is, so many seconds after it began.</summary>
    public static float Soft(double since) { var part = (float)Math.Clamp(since / Change, 0, 1); return part * part * (3 - 2 * part); }

    /// <summary>The constellation that is out: which one, how many seconds it has been, and a number that places it in the sky.</summary>
    public static (int Sign, float Age, ulong Place)? Sign(double time)
    {
        var stretch = (long)Math.Floor(time / Stretch);
        var chance = Mix(stretch, 2);
        if (chance % 10 >= 6) return null;                               // 6 of 10 stretches have one
        var start = stretch * Stretch + Unit(Mix(stretch, 3)) * (Stretch - Shown);
        var age = time - start;
        return age < 0 || age >= Shown ? null : ((int)(Mix(stretch, 4) % Signs), (float)age, Mix(stretch, 5));
    }

    /// <summary>The same numbers on every PC, unlike .NET's own hash codes.</summary>
    public static ulong Mix(long a, long b)
    {
        var x = unchecked((ulong)a * 0x9E3779B97F4A7C15 + (ulong)b * 0xD1B54A32D192ED03 + 0x632BE59BD9B4E019);
        x = unchecked((x ^ x >> 30) * 0xBF58476D1CE4E5B9);
        x = unchecked((x ^ x >> 27) * 0x94D049BB133111EB);
        return x ^ x >> 31;
    }

    public static float Unit(ulong mixed) => (mixed >> 40) / (float)(1 << 24);
}
