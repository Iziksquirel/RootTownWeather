namespace RootTownWeather;

/// <summary>What the sky can do. Aurora, Rainbow, DiamondDust and Finale (of the fireworks) are not weather of their own: they are worked out on top of it.</summary>
public enum Look { Clear, Meteors, Fog, HugeMoon, RedMoon, Rain, Snow, CloudBank, Storm, Aurora, Rainbow, BigShower, Blizzard, DiamondDust, Wind, Sunbeams, Fireflies, BlueFireflies, BlueMoon, DoubleRainbow, NightClouds, Fireworks, Finale
    , EmberWind, StarRain, GoddessLight, CannonEcho, CodeRain, DeletedData, SquareFireworks, BorrowedSky, Unfinished, MadGrass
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

    /// <summary>The weather of a turn in a town. At New Year there is nothing that would hide the fireworks, in no town and at no time: clear instead of fog and clouds around the town, snow instead of a blizzard. From half an hour before, as one weather fades into the next.</summary>
    public static Look Of(Town town, long turn)
    {
        var look = Usual(town, turn);
        return turn < NewYear - 1 || turn >= NewYearOver ? look : look switch { Look.Fog or Look.CloudBank => Look.Clear, Look.Blizzard => Look.Snow, _ => look };
    }

    /// <summary>The weather of a turn in a town: how many of 20 turns each one has.</summary>
    private static Look Usual(Town town, long turn)
    {
        if (town.Fires != null)
        {
            if (Show(turn)) return Look.Fireworks;
            if (Show(turn + 1)) return Look.Clear;                         // so that no fog, rain or cloud is left when it begins
        }
        if (town.Relic || town.Slum)                                       // always night there
        {
            var left = (int)(Mix(turn, 500) % 20);
            foreach (var (own, many) in town.Turns!) if ((left -= many) < 0) return own;
        }
        if (!town.Festive && Big(turn) && (town.Turns == null || Hour.At((turn + 0.5) * Turn).Night > 0.99f)) return Look.BigShower;
        if (town.Turns == null) return Of(turn);
        if (Over(town)) return Of(Towns.DunLoireag, turn) switch { Look.Fog when Mix(turn, 105) % 2 == 0 => Look.CloudBank, Look.Fireflies or Look.BlueFireflies => Look.Clear, var look => look };
        var night = Hour.At((turn + 0.5) * Turn).Night;
        // Of the turns at night one in ten has fireflies and one in ten blue ones; big meteor showers have had one in ten already
        if (Under(town) && night > 0.99f && Mix(turn, 109) % 9 is < 2 and var kind) return kind == 0 ? Look.Fireflies : Look.BlueFireflies;
        var at = (int)(Mix(turn, 100 + town.Key) % 20);
        foreach (var (look, many) in town.Turns) if ((at -= many) < 0) return look == Look.Sunbeams && night > 0.2f ? Look.Clear : look;
        return Look.Clear;
    }

    /// <summary>Fort Ouph floats above Dun Loireag. So it always has the same weather at the same time, only seen from above: rain, snow and fog lie below it. In half of the fogs the cloud reaches up to the fort (CloudBank).</summary>
    public static bool Over(Town town) => town.Number == Towns.FortOuph.Number;
    public static bool Under(Town town) => town.Number == Towns.DunLoireag.Number;

    /// <summary>The thunderstorm in the middle of a rain, in seconds since its turn began; null = it only rains, as in two of three. It always rains before it and after it.</summary>
    public static (double From, double To)? Storm(long turn)
    {
        if (Of(Towns.DunLoireag, turn) != Look.Rain || Mix(turn, 106) % 3 != 0) return null;
        var from = 60 * (6 + 4 * Unit(Mix(turn, 107)));
        return (from, from + 60 * (9 + 5 * Unit(Mix(turn, 108))));
    }

    /// <summary>One in ten of the turns at night has a big meteor shower, over all the towns at once. A night is eight whole turns.</summary>
    public static bool Big(long turn) => Mix(turn, 81) % 10 == 0;

    /// <summary>New Year in the server's time (US Eastern, 5 hours behind UTC then): from midnight as January 1, 2027, begins to the end of January 3. All towns stay at night (Hour.At; Mac Anu by the game itself), none has fog, and the towns with Fires have a show every nine hours.</summary>
    public static readonly long NewYear = (long)((new DateTime(2027, 1, 1, 5, 0, 0) - DateTime.UnixEpoch).TotalSeconds / Turn), NewYearOver = NewYear + (long)(3 * 86400 / Turn);

    /// <summary>During New Year's days the game itself makes Mac Anu dark and has fireworks there. So nothing is changed in that town then: no colours, sky, weather or lamps; only the clock tower keeps its hands and its bell.</summary>
    public static bool LeftToTheGame(Town? town, double time) => town?.Number == Towns.MacAnu.Number && time >= NewYear * Turn && time < NewYearOver * Turn;

    /// <summary>Whether a turn is a show: the first of every nine hours, so that the first one begins with the year, and the very last turn, so that its finale ends with the third day. Nine in all, at the same time in all towns.</summary>
    public static bool Show(long turn) => turn >= NewYear && turn < NewYearOver && ((turn - NewYear) % (long)(Hour.Whole / Turn) == 0 || turn == NewYearOver - 1);

    /// <summary>When the fireworks that go on in a turn are over: at the end of the last turn in a row that has them.</summary>
    public static double ShowEnds(Town town, long turn) { while (Of(town, turn) == Look.Fireworks) turn++; return turn * Turn; }

    /// <summary>The start and the end of each show that isn't over yet, one after the other.</summary>
    public static double[] Shows(Town town, double time)
    {
        var all = new List<double>();
        for (var turn = Math.Max(NewYear, (long)Math.Floor(time / Turn)); turn < NewYearOver; turn++)
        {
            if (Of(town, turn) != Look.Fireworks) continue;
            var end = ShowEnds(town, turn);
            while (Of(town, turn - 1) == Look.Fireworks) turn--;
            all.AddRange([turn * Turn, end]);
            turn = (long)(end / Turn);
        }
        return [.. all];
    }

    /// <summary>Carmina's, in the other turns: of 18 there are 5 clear, 4 meteors, 3 fog, 3 clouds, 1 a huge moon, 1 a red one and 1 a blue one.</summary>
    public static Look Of(long turn) => (int)(Mix(turn, 1) % 18) switch { 0 => Look.BlueMoon, 6 or 11 or 15 => Look.NightClouds, < 7 => Look.Clear, < 12 => Look.Meteors, < 16 => Look.Fog, 16 => Look.HugeMoon, _ => Look.RedMoon };

    /// <summary>The weather now, the one it is changing from, and how far that is: 1 = all of the new one.</summary>
    public static (long Turn, Look Now, Look Before, float Part) At(Town town, double time)
    {
        var turn = (long)Math.Floor(time / Turn);
        var since = time - turn * Turn;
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
