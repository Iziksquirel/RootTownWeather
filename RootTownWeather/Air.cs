using System.Numerics;

namespace RootTownWeather;

/// <summary>The weather and the hour of a town at one moment, and what they do to its colours.</summary>
public sealed class Air
{
    public long Turn, Before;
    public Look Now, Was;
    /// <summary>How much of the new weather there is.</summary>
    public float Part;
    public Hour Hour;
    /// <summary>The rainbow has a second one around it.</summary>
    public bool Double;
    /// <summary>When the fireworks are over, right after their finale.</summary>
    public double End = double.PositiveInfinity;
    /// <summary>Only the finale, again and again.</summary>
    public bool Again;
    /// <summary>When the Mad Grass began, for Net Slum.</summary>
    public double Began;
    public float Aurora, Rainbow, DiamondDust;
    /// <summary>How dark it is around the player: the night of the town, or the one that another addon lets fall around a spot in Dun Loireag.</summary>
    public float Dark;
    /// <summary>The storm is overhead (Dun Loireag). Then it rains as well, and counts as rain in everything.</summary>
    public bool Under;
    /// <summary>Rain, snow and fog are below (Fort Ouph): they don't fall or lie in the town, so they count only in Below.</summary>
    public bool Over;
    public float Much(Look look) => Over && (look is Look.Rain or Look.Snow or Look.Fog) ? 0 : One(look) + (Under && look == Look.Rain ? One(Look.Storm) : 0);
    public float Below(Look look) => Over ? One(look) : 0;
    /// <summary>When the first of the fireworks goes up, some seconds after the town went dark. Long ago, if they were picked in the settings.</summary>
    public double Start = double.NegativeInfinity;
    /// <summary>How many of the fireworks are let off at a moment near this one: none before the start, and none from the finale on, which has its own.</summary>
    public float LetOff(double when)
    {
        if (Now != Look.Fireworks && Was != Look.Fireworks || Again || when >= End - Sky.FinaleLasts) return 0;
        return when < Start + (Start == Weather.FirstShell ? Sky.Volley : 0) ? 0 : 1;          // the volley is on its own then
    }
    /// <summary>How far the town is into a show: its people are up then, whatever its own time is, so the windows are lit.</summary>
    public float Festive;
    /// <summary>How much of this addon's own sky there is. None while the game has a sky of its own there, which lies behind it.</summary>
    public float OwnSky = 1;
    /// <summary>The look was picked in the settings, so it is just that.</summary>
    public bool Picked;
    internal float One(Look look) => (Now == look ? Part : 0) + (Was == look ? 1 - Part : 0);

    /// <summary>Works it out. Only = a look to keep, kept = a time of day to keep (0 = by the clock). Live = how many seconds the game's own dark sky over this town has lasted.</summary>
    public static Air At(Town town, double time, Look? only, int kept, double? live = null)
    {
        var air = new Air { Hour = Hour.At(time), Under = Weather.Under(town), Over = Weather.Over(town) };
        (air.Turn, air.Now, air.Was, air.Part) = Weather.At(town, time);
        var shown = only is { } one && town.Can(one) ? only : null;
        air.Picked = shown != null;
        if (shown is { } keep) (air.Now, air.Was, air.Part) = keep is Look.Aurora or Look.Rainbow or Look.DoubleRainbow or Look.DiamondDust ? (Look.Clear, Look.Clear, 1) : keep == Look.Finale ? (Look.Fireworks, Look.Fireworks, 1) : (keep, keep, 1);
        // Nothing may fall or drift before the game's fireworks in Mac Anu. The addon sees when they begin, but the hours are known as well, so it is clear then in any case
        var quiet = town.Number == Towns.MacAnu.Number ? Weather.Quiet(time) : 0;
        if (quiet > 0) (air.Was, air.Now, air.Part) = (air.Part >= 0.5f ? air.Now : air.Was, Look.Clear, quiet);
        if (quiet > 0 && Weather.Show(air.Turn)) air.OwnSky = 1 - Weather.Dimmed(time - air.Turn * Weather.Turn);
        air.Again = shown == Look.Finale;
        air.Began = shown == null ? air.Turn * Weather.Turn : Slum.Picked + Math.Floor((time - Slum.Picked) / Slum.GrassAgain) * Slum.GrassAgain;   // picked by hand it starts then, and over again
        var dims = live is { } since0 ? Weather.Dimmed(since0) : 0;
        if (dims > 0)
        {
            // the weather goes, and at the end it comes back; nothing falls or drifts before the game's own sky
            var usual = air.Part >= 0.5f ? air.Now : air.Was;
            (air.Was, air.Now, air.Part, air.OwnSky) = (usual, Look.Fireworks, dims, Math.Min(air.OwnSky, 1 - dims));
        }
        var show = dims <= 0 && shown == null && (air.Now == Look.Fireworks || air.Was == Look.Fireworks);
        if (show) (air.Start, air.End) = (air.Turn * Weather.Turn + Weather.Dims, air.Turn * Weather.Turn + Weather.Dims + Weather.ShowLasts);
        if (!town.Cycle) return air;
        if (kept == 0 && shown is Look.Fireworks or Look.Finale) kept = 3;       // they are for the night
        if (kept != 0) air.Hour = Hour.Kept(kept, air.Hour.Day);
        if (show && air.Much(Look.Fireworks) is > 0 and var dark && air.Hour.Night < 1)        // the town goes dark for a show, whatever time it is
        {
            var usual = air.Hour;
            air.Hour = Hour.Kept(3, usual.Day) with { Night = usual.Night + (1 - usual.Night) * dark, Gold = usual.Gold * (1 - dark), Evening = usual.Evening, SinceSunrise = usual.SinceSunrise };
            air.Festive = dark;
        }
        // The clock on the tower goes on by the town's own time
        if (dims > 0) (air.Festive, air.Hour) = (dims, air.Hour with { Night = air.Hour.Night + (1 - air.Hour.Night) * dims, Gold = air.Hour.Gold * (1 - dims) });
        air.Dark = Math.Max(air.Hour.Night, town.Number == Towns.DunLoireag.Number ? Tone.Candle : 0);
        var night = Math.Clamp(air.Hour.Night * 2 - 1, 0, 1);
        if (town.AuroraSide != null) air.Aurora = air.OwnSky * night * (shown == Look.Aurora || shown == null && Hour.Aurora(air.Hour.Day) ? 1 : 0) * (1 - air.Much(Look.Rain)) * (1 - air.Much(Look.Fog)) * (1 - air.Much(Look.Snow)) * (1 - air.Much(Look.CloudBank)) * (1 - air.Much(Look.Blizzard));
        if (town.Festive) air.DiamondDust = shown == Look.DiamondDust ? 1 : shown == null || shown == Look.Clear ? Glitter(air.Hour) * air.Much(Look.Clear) : 0;
        air.DiamondDust *= 1 - quiet;
        if (town.RainbowSide != null)
        {
            // after rain, by day: it comes with the first sun and is gone after some minutes
            var since = time - air.Turn * Weather.Turn;
            var some = air.Was == Look.Rain && air.Now == Look.Clear && !Weather.Show(air.Turn) && Weather.Mix(air.Turn, 61) % 10 < 6 ? (float)(Math.Clamp((since - 40) / 60, 0, 1) * Math.Clamp((780 - since) / 120, 0, 1)) : 0;
            air.Double = shown == Look.DoubleRainbow || shown == null && Weather.Mix(air.Turn, 62) % 20 == 0;     // super rare: one rainbow in twenty
            air.Rainbow = (shown is Look.Rainbow or Look.DoubleRainbow ? 1 : shown == null ? some : 0) * (1 - air.Hour.Night) * (1 - air.Hour.Gold) * air.OwnSky;
        }
        return air;
    }

    /// <summary>Diamond dust: from the first light until about an hour after sunrise, on seven mornings of ten.</summary>
    public static float Glitter(Hour h)
    {
        if (h.Night > 0.99f || Weather.Mix(h.Evening ? h.Day - 1 : h.Day, 91) % 10 >= 7) return 0;
        var since = h.SinceSunrise > Hour.Whole / 2 ? h.SinceSunrise - Hour.Whole : h.SinceSunrise;
        return (float)(Math.Clamp((since + 1100) / 700, 0, 1) * Math.Clamp((2700 - since) / 900, 0, 1));
    }

    /// <summary>What the town's colours are multiplied with. Flash = lightning, 0 to 1.</summary>
    public Shade Shade(Town town, float flash = 0)
    {
        var night = town.Night!;
        var (n, g) = (Hour.Night, Hour.Gold);
        var (rain, fog, snow, storm, bank) = (Much(Look.Rain), Much(Look.Fog) + Much(Look.Blizzard), Much(Look.Snow), Under ? 0 : Much(Look.Storm), Much(Look.CloudBank));
        var above = Under ? Much(Look.Storm) : 0;
        var dull = Math.Clamp(rain + 0.6f * fog + 0.6f * snow + bank, 0, 1);
        g *= 1 - 0.75f * dull;
        static Vector3 V(float r, float g, float b) => new(r, g, b);
        Vector3 Mix(Vector3 a, float much) => Vector3.Lerp(Vector3.One, a, much);
        var ground = Mix(V(0.70f, 0.74f, 0.80f), rain) * Mix(V(1.10f, 1.14f, 1.20f), snow) * Mix(Vector3.Lerp(V(0.92f, 0.94f, 0.97f), V(0.66f, 0.66f, 0.70f), n), fog);
        var light = V(0.75f, 0.80f, 1) * flash;
        // From the day over the gold of dusk to the night. Most towns are painted as by day; Fort Ouph has looks of its own for day and dusk.
        Vector3 Go(Func<NightLook, Vector3> of, Vector3 gold) => town.ByDay is { } day && town.AtDusk is { } dusk ? Vector3.Lerp(Vector3.Lerp(of(day), of(dusk), Math.Clamp(g * 1.4f, 0, 1)), of(night), n * n) : Mix(of(night), n) * Mix(gold, g);
        var s = new Shade
        {
            Sky = new Vector4[night.Sky.Length],
            Cloud = Go(l => l.Cloud, V(1.35f, 0.80f, 0.62f)) * Mix(V(0.62f, 0.66f, 0.72f), rain) * Mix(V(0.34f, 0.36f, 0.42f), storm) * Mix(V(0.58f, 0.61f, 0.67f), Below(Look.Rain)) * Mix(V(1.12f, 1.12f, 1.10f), Below(Look.Snow)) + light * (town.CloudSea < 0 ? 0.6f : 0.25f),
            Ground = Go(l => l.Ground, V(1.14f, 0.86f, 0.66f)) * ground * (1 - 0.18f * above) + light * (0.10f + 0.10f * above),
            Extra = Go(l => l.Extra, V(1.14f, 0.86f, 0.66f)) * ground + light * 0.10f,
            Gift = Go(l => l.Gift, Vector3.One) * ground,
            Snowman = Go(l => l.Snowman, Vector3.One) * ground,
            Water = Go(l => l.Water, V(1.20f, 0.84f, 0.66f)) * ground + light * 0.10f,
            OnPeople = Go(l => l.OnPeople, V(1.05f, 0.90f, 0.80f)) * Mix(V(0.90f, 0.92f, 0.95f), rain),
            SunOnPeople = Go(l => l.SunOnPeople, V(1.05f, 0.80f, 0.55f)) * Mix(V(0.55f, 0.58f, 0.62f), dull),
            Sun = Math.Clamp(1 - n * 3, 0, 1) * (1 - dull),
            Lamps = Math.Clamp(n + 0.15f * dull, 0, 1),
            Even = town.Canals ? Math.Clamp(n * 1.2f, 0, 1) : 0,
        };
        var sky = Mix(V(0.55f, 0.56f, 0.58f), rain) * (1 - 0.3f * above) * Mix(V(0.80f, 0.80f, 0.82f), Math.Max(fog, snow));
        for (var i = 0; i < s.Sky.Length; i++) { var k = i; var c = Go(l => new(l.Sky[k].Y, l.Sky[k].Z, l.Sky[k].W), V(1.25f, 0.76f, 0.66f)) * sky; s.Sky[i] = new(night.Sky[i].X, c.X, c.Y, c.Z); }
        return s;
    }

    /// <summary>The colour of fog, cloud and rain at this hour.</summary>
    public Vector3 Lit(Vector3 byDay, Vector3 byNight) => Vector3.Lerp(byDay, byNight, Dark) * Vector3.Lerp(Vector3.One, new(1.08f, 0.84f, 0.70f), Hour.Gold * 0.8f * (1 - Dark * Dark));
}
