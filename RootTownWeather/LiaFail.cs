using System.Numerics;

namespace RootTownWeather;

/// <summary>Ω Lia Fail, the root town of the Omega server. Always night; over its plaza hangs a giant glowing rock, and most of its weather has to do with that rock..</summary>
public static class Lia
{
    /// <summary>The rock: its middle and how wide it is. It hangs still (measured in a video); only the small rocks around it bob up and down.</summary>
    public static readonly Vector3 Rock = new(-18, -7622, 4893);
    public const float RockSize = 915;
    /// <summary>The round plaza below it is flat between these two distances from its middle; in the middle is a crater.</summary>
    public const float Floor = 2099, FloorFrom = 1680, FloorTo = 2960;

    // The dome is 34,324 wide around (0, -4322), foot at -1,510, top at 19,160, and drawn with a corner every 18 degrees upwards, so its flat pieces come a little further in than the
    // ball they stand for. The mountains reach out nearly as far, but no higher than 1,300 there.
    public static readonly Town Town = new(5, "Lia Fail", new(0, -4322), 33000, 19900, -1510, 0.03f, new(0.030f, 0.041f, 0.066f), 260, 6500, 1500,
        [(-1.57f, 1.2f), (1.57f, 1.2f)])
    {
        Fires = -MathF.PI / 2 /* behind the rock, seen from the gate and the stairs */, FiresWide = 0.54f, FiresUp = 0.24f, Gate = new(0, 2708, 0), AuroraSide = -MathF.PI / 2, Relic = true,
        // of 20 turns; the two rare ones have one in ten each
        Turns = [(Look.Clear, 4), (Look.EmberWind, 4), (Look.Rain, 4), (Look.Fog, 2), (Look.StarRain, 2), (Look.GoddessLight, 2), (Look.CannonEcho, 2)],
        // the shops: where their light falls out, all towards the plaza's middle
        FogLights = [new(new(0, -12330, 2330), new(1, 0.66f, 0.32f), 1000, new(0, 1)), new(new(-3380, -10960, 2330), new(1, 0.66f, 0.32f), 1000, new(0.707f, 0.707f)), new(new(-4730, -7616, 2330), new(1, 0.66f, 0.32f), 1000, new(1, 0)), new(new(4730, -7616, 2330), new(1, 0.66f, 0.32f), 1000, new(-1, 0))],
    };

    /// <summary>The blue lanterns along the stairs and around the plaza.</summary>
    public static readonly Vector3[] Lanterns =
    [
        new(-267, 1622, 143), new(281, 1622, 143), new(-265, 1316, 304), new(271, 1316, 304), new(-245, 1012, 466), new(249, 1012, 466), new(-224, 705, 628),
        new(233, 705, 628), new(-216, 400, 789), new(225, 400, 789), new(-202, 93, 951), new(215, 93, 951), new(-203, -212, 1113), new(206, -212, 1113),
        new(-267, -2565, 1194), new(281, -2565, 1194), new(-265, -2871, 1355), new(271, -2871, 1355), new(-245, -3175, 1517), new(249, -3175, 1517), new(-224, -3482, 1679),
        new(233, -3482, 1679), new(-216, -3787, 1840), new(225, -3787, 1840), new(-202, -4095, 2002), new(215, -4095, 2002), new(-203, -4399, 2164), new(206, -4399, 2164),
        new(-1710, -5194, 2204), new(1716, -5198, 2204), new(-2378, -5844, 2204), new(2382, -5850, 2204), new(-2930, -7150, 2204), new(2932, -7157, 2204), new(-2932, -8080, 2204),
        new(2930, -8087, 2204), new(-2424, -9328, 2204), new(2404, -9356, 2204), new(-1774, -9996, 2204), new(1747, -10016, 2204), new(-474, -10548, 2204), new(456, -10551, 2204),
    ];

    /// <summary>The thunderstorm in the middle of a rain, in seconds since its turn began; null = it only rains, as in two of three. As in Dun Loireag it always rains before it and after it.</summary>
    public static (double From, double To)? Storm(long turn)
    {
        if (Weather.Show(turn) || Weather.Of(Town, turn) != Look.Rain || Weather.Mix(turn, 506) % 3 != 0) return null;
        var from = 60 * (6 + 4 * Weather.Unit(Weather.Mix(turn, 507)));
        return (from, from + 60 * (9 + 5 * Weather.Unit(Weather.Mix(turn, 508))));
    }

    // One bolt after the other, all of them into the rock
    private const double Every = 7.9;
    /// <summary>The bolt of this moment: how bright (0 to 1), how many seconds it has been, and a number to tell it from others.</summary>
    public static (float Light, float Age, ulong Seed) Bolt(double time)
    {
        var count = (long)Math.Floor(time / Every);
        float U(int k) => Weather.Unit(Weather.Mix(count, 510 + k));
        if (U(0) < 0.2f) return default;
        var t = (float)(time - count * Every - U(1) * (Every - 1.8));
        if (t is < 0 or > 1.6f) return default;
        static float Pulse(float t) => t < 0 ? 0 : MathF.Min(1, t / 0.05f) * MathF.Exp(-t * 5.5f);
        return (MathF.Max(Pulse(t), MathF.Max(0.8f * Pulse(t - 0.20f - 0.1f * U(2)), U(3) > 0.5f ? 0.6f * Pulse(t - 0.60f) : 0)), t, Weather.Mix(count, 519));
    }

    /// <summary>The same for the thunder: when, how far, which one and where.</summary>
    public static IEnumerable<(double At, float Far, ulong Seed, Vector3 Place)> Strikes(double from, double to)
    {
        for (var count = (long)Math.Floor(from / Every); count * Every <= to; count++)
        {
            if (Weather.Unit(Weather.Mix(count, 510)) < 0.2f) continue;
            var at = count * Every + Weather.Unit(Weather.Mix(count, 511)) * (Every - 1.8);
            if (at >= from && at < to) yield return (at, 0.25f, Weather.Mix(count, 519), Rock);
        }
    }

    /// <summary>The echo of the cannon, again and again: the rock gathers light for a while, sends it into the sky, and cools down.</summary>
    public const double Round = 80, Gathers = 26, Fires = 11;
    public static (float Charge, float Beam, float Since) Shot(double time)
    {
        var t = (float)(time % Round);
        static float E(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
        const float gathers = (float)Gathers, fires = (float)Fires;
        var charge = t < gathers ? MathF.Pow(t / gathers, 1.6f) : 1 - E((t - gathers - fires * 0.6f) / 14);
        var beam = t < gathers ? 0 : E((t - gathers) / 0.35f) * (1 - E((t - gathers - fires + 4) / 4));
        return (charge, beam, t - gathers);
    }
}

public sealed partial class Sky
{
    private const int SkirtAcross = 28, HaloSides = 30, LiaMost = GameSkyMost + LightsMost;
    private int LiaRoom => LiaMost - Corners.Count;

    // What the sky over Lia Fail is like in each weather: at the horizon, overhead, and how much of the town's own clouds it covers
    private static readonly (Look Look, Vector3 Low, Vector3 High, float Thick)[] LiaSkies =
    [
        (Look.Clear, new(0.085f, 0.120f, 0.215f), new(0.022f, 0.034f, 0.092f), 0.93f),
        (Look.Fireworks, new(0.060f, 0.080f, 0.150f), new(0.018f, 0.028f, 0.075f), 0.94f),
        (Look.EmberWind, new(0.34f, 0.125f, 0.060f), new(0.105f, 0.038f, 0.040f), 0.66f),
        (Look.Rain, new(0.115f, 0.135f, 0.170f), new(0.060f, 0.072f, 0.098f), 0.80f),
        (Look.Storm, new(0.090f, 0.100f, 0.150f), new(0.035f, 0.040f, 0.070f), 0.90f),
        (Look.Fog, new(0.036f, 0.048f, 0.074f), new(0.022f, 0.030f, 0.050f), 0.90f),
        (Look.StarRain, new(0.150f, 0.080f, 0.105f), new(0.034f, 0.026f, 0.072f), 0.92f),
        (Look.GoddessLight, new(0.070f, 0.125f, 0.165f), new(0.020f, 0.036f, 0.075f), 0.92f),
        (Look.CannonEcho, new(0.050f, 0.095f, 0.210f), new(0.014f, 0.026f, 0.085f), 0.93f),
    ];

    private void Relic(Town town, Camera camera, double time, Air air)
    {
        var (storm, mist) = (air.Much(Look.Storm), air.Much(Look.Fog));
        var rain = air.Much(Look.Rain) + storm;
        var (ember, stars, goddess, cannon) = (air.Much(Look.EmberWind), air.Much(Look.StarRain), air.Much(Look.GoddessLight), air.Much(Look.CannonEcho));
        var bolt = storm > 0.01f ? Lia.Bolt(time) : default;
        var flash = storm * bolt.Light * FlashMuch;
        var shot = cannon > 0 ? Lia.Shot(time) : default;
        var (charge, beam) = (cannon * shot.Charge, cannon * shot.Beam);
        var open = Math.Clamp(air.Much(Look.Clear) + 0.6f * air.Much(Look.Fireworks) + goddess * 0.75f + cannon * 0.8f + stars * 0.7f, 0, 1);
        var breath = 0.5f + 0.5f * MathF.Sin((float)(time * 0.9 % Math.Tau));

        // --- the sky, from the back to the front ---
        LiaSky(town, camera, air, new Vector3(0.30f, 0.34f, 0.52f) * flash + new Vector3(0.10f, 0.20f, 0.42f) * beam);
        if (open > 0.02f) Stars(town, camera, time, open, 4200);
        if (air.Much(Look.Clear) > 0.05f) Meteors(town, camera, time, air.Turn, 0, air.Much(Look.Clear));   // one now and then
        if (goddess > 0.01f) { Aurora(town, camera, time, 1.15f * goddess); Aurora(town with { AuroraSide = town.AuroraSide + MathF.PI }, camera, time + 500, 0.8f * goddess); }
        if (rain > 0.01f) LiaClouds(camera, time, rain, Vector3.Lerp(new(0.105f, 0.120f, 0.150f), new(0.062f, 0.070f, 0.100f), storm) + new Vector3(0.40f, 0.44f, 0.62f) * flash);
        if (stars > 0.01f) Burning(town, camera, time, air, stars);
        if (cannon > 0.01f) SkyRings(town, camera, shot, cannon);

        if (air.Now == Look.Fireworks || air.Was == Look.Fireworks) Fireworks(town, camera, time, air, LiaRoom - 3500);

        // --- the rock ---
        var warm = Math.Clamp(1 - cannon - goddess, 0, 1);
        var fire = new Vector3(1, 0.46f, 0.14f);
        var flicker = 1 + 0.10f * MathF.Sin((float)(time * 3.1 % Math.Tau)) + 0.07f * MathF.Sin((float)(time * 7.3 % Math.Tau));
        var heat = warm * (0.26f + 0.05f * breath + 0.10f * mist + 0.10f * stars - 0.08f * rain) + 0.62f * ember * flicker;
        Halo(camera, fire, heat, 1 + 0.55f * ember + 0.5f * mist, 0.10f * warm + 0.30f * ember);
        if (goddess > 0) Halo(camera, new(1, 0.86f, 0.52f), goddess * (0.50f + 0.10f * breath), 1.35f, 0.38f * goddess);
        if (cannon > 0) Halo(camera, new(0.30f, 0.62f, 1), cannon * (0.34f + 0.05f * breath) + 0.55f * charge + 0.3f * beam, 1.1f + 0.5f * charge + 0.8f * beam, cannon * 0.62f + 0.30f * charge);
        if (flash > 0.01f) Halo(camera, new(0.72f, 0.78f, 1), 0.85f * flash, 1.7f, 0.45f * flash);
        // what of its light falls on the plaza
        PlazaGlow(camera, fire, 0.05f * warm + 0.20f * ember * flicker);
        if (goddess > 0) PlazaGlow(camera, new(1, 0.86f, 0.52f), 0.13f * goddess);
        if (cannon > 0) PlazaGlow(camera, new(0.34f, 0.64f, 1), 0.07f * cannon + 0.16f * charge + 0.14f * beam);
        if (flash > 0.01f) PlazaGlow(camera, new(0.72f, 0.78f, 1), 0.26f * flash);

        if (ember > 0.01f) Flames(camera, time, ember);
        if (rain > 0.01f) { Wet(camera, rain, flash); Steam(camera, time, rain, flash); }
        if (flash > 0.01f) Struck(camera, bolt.Seed, storm, bolt.Light * FlashMuch, bolt.Age);
        if (cannon > 0.01f) Cannon(town, camera, time, shot, cannon);

        // --- the air ---
        if (mist > 0.003f)
        {
            // it rises from the lake below: first there, then up the stairs, and over the plaza at last
            var up = Ease(mist);
            Fog(camera, time, Math.Clamp(mist * 3, 0, 1), town.FogColour, town.FogFrom, town.FogTo, 1100 + 1500 * up, -1500 + 4900 * up, 0.8f, 16, thin: 1.7f);
        }
        GateLight(town, camera, time, 1, mist);
        Lanterns(camera, time, 0.34f + 0.12f * rain + 0.34f * mist, 210 + 230 * mist, mist, town.FogTo);
        if (mist > 0.02f)
        {
            Halo(camera, fire, 0.55f * mist, 2.1f, 0.30f * mist);         // through the fog
            foreach (var shop in town.FogLights.OrderByDescending(s => Vector3.DistanceSquared(s.At, camera.Eye)))
            {
                var way = shop.At - camera.Eye;
                var far = way.Length();
                if (far < 60 || !camera.Facing(way / far, 0.08f + shop.Size / far)) continue;
                Glow(camera, shop, 0.62f * mist * MathF.Max(0.25f, MathF.Exp(-MathF.Max(0, far - 800) / town.FogTo)), way, far, 1);
            }
        }
        for (var round = 2; round >= 0; round--)
        {
            if (rain > 0.01f) Rain(camera, time, rain, new Vector3(0.55f, 0.64f, 0.78f) + new Vector3(0.3f) * flash, round, Math.Min(LiaRoom, 2200));
            if (ember > 0.01f) Embers(camera, time, ember, round, Math.Min(LiaRoom, 2600));
            if (goddess > 0.01f) Motes(camera, time, goddess, round, Math.Min(LiaRoom, 2600));
        }
        _lights = Math.Max(0, Corners.Count - GameSkyMost);
    }

    // The town's own sky is a layer of clouds all over. This goes before it: as if they opened up, or closed in
    private void LiaSky(Town town, Camera camera, Air air, Vector3 more)
    {
        var (low, high, thick) = (Vector3.Zero, Vector3.Zero, 0f);
        foreach (var (look, l, h, t) in LiaSkies) { var much = air.Much(look) * t; low += l * much; high += h * much; thick += much; }
        if (thick < 0.004f) return;
        (low, high) = (low / thick + more, high / thick + more * 0.7f);
        ReadOnlySpan<float> ups = [-0.05f, 0.02f, 0.10f, 0.26f, 0.52f, 0.95f, MathF.PI / 2];
        var up = ups.ToArray();
        Corner C(int x, int y) => OnSky(town, camera, Direction(x % SkirtAcross * MathF.Tau / SkirtAcross, up[y]), Vector3.Lerp(low, high, MathF.Sqrt(Math.Clamp(up[y] / 1.1f, 0, 1))), thick * (y switch { 0 => 0, 1 => 0.75f, _ => 1 }), 0.985f);
        for (var y = 0; y < up.Length - 1; y++) for (var x = 0; x < SkirtAcross; x++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
    }

    private void LiaClouds(Camera camera, double time, float much, Vector3 colour)
    {
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, 520 + k));
        const int many = 34;
        const float reach = 19000;
        for (var i = 0; i < many; i++)
        {
            var x = (float)((U(i, 1) * 2 * reach + time * (150 + 90 * U(i, 2))) % (2 * reach)) - reach;
            var lane = ((i * 13 % many + U(i, 3)) / many * 2 - 1) * reach;
            var middle = new Vector3(0, -4322, 9000 + 1500 * U(i, 4)) + Blows * x + Across0 * lane;
            var soft = much * Math.Clamp((1 - MathF.Sqrt(x * x + lane * lane) / (reach * 1.05f)) * 4, 0, 1) * (0.55f + 0.35f * U(i, 5));
            var (lang, wide) = (3000 + 2000 * U(i, 6), 2300 + 1500 * U(i, 7));
            if (soft < 0.01f || !camera.Sees(middle, lang * 1.3f)) continue;
            var from = Corners.Count;
            Cloud(middle, Blows * lang, Across0 * wide, -wide * 0.22f, colour * 0.75f, colour * 1.5f, soft, i);
            Moved(from, Blows * (float)(Step * (150 + 90 * U(i, 2))));
        }
    }

    // Light around the rock and over it. The disc stands at the rock's middle, so the rock itself hides the inside of it; front lies before the rock, as if it glowed by itself
    private void Halo(Camera camera, Vector3 colour, float much, float reach, float front)
    {
        if (much < 0.004f && front < 0.004f) return;
        var way = Lia.Rock - camera.Eye;
        var far = way.Length();
        if (far < 1100 || !camera.Sees(Lia.Rock, Lia.RockSize * (1 + 2.2f * reach))) return;
        way /= far;
        var (right, up) = Frame(way);
        Corner C(int k, float r, float a, float nearer) { var (s, c) = MathF.SinCos(k * MathF.Tau / HaloSides); var at = Lia.Rock - way * nearer + (right * c + up * s) * r; return At(at, colour, a * Ease(Math.Clamp((at.Z - 2500) / 1500, 0, 1))); }   // not down to the ground, where it would be cut off
        ReadOnlySpan<(float R, float A)> rings = [(0.80f, 1), (1.05f, 0.80f), (1.45f, 0.40f), (2.10f, 0.15f), (3.10f, 0)];
        for (var i = 0; i < 4; i++)
        {
            float R(int j, ReadOnlySpan<(float R, float A)> s) => Lia.RockSize * (1 + MathF.Max(0, s[j].R - 1) * reach) * MathF.Min(1, s[j].R);
            var (r0, r1, a0, a1) = (R(i, rings), R(i + 1, rings), Math.Clamp(much * rings[i].A, 0, 0.95f), Math.Clamp(much * rings[i + 1].A, 0, 0.95f));
            for (var k = 0; k < HaloSides; k++) Four(C(k, r0, a0, 0), C(k, r1, a1, 0), C(k + 1, r1, a1, 0), C(k + 1, r0, a0, 0));
        }
        if (front < 0.004f) return;
        var close = Lia.RockSize * 1.08f;
        var (inner, outer, a) = (Lia.RockSize * 0.72f * (1 - close / far), Lia.RockSize * 1.35f * (1 - close / far), MathF.Min(0.85f, front));
        for (var k = 0; k < HaloSides; k++) { Corners.AddRange([C(0, 0, a, close), C(k, inner, a * 0.85f, close), C(k + 1, inner, a * 0.85f, close)]); Four(C(k, inner, a * 0.85f, close), C(k, outer, 0, close), C(k + 1, outer, 0, close), C(k + 1, inner, a * 0.85f, close)); }
    }

    private static Vector3 OnPlaza(float around, float out_, float up) { var (s, c) = MathF.SinCos(around); return new(Lia.Rock.X + c * out_, Lia.Rock.Y + s * out_, Lia.Floor + up); }

    private void PlazaGlow(Camera camera, Vector3 colour, float much)
    {
        const int sides = 40, rows = 3;
        if (much < 0.004f || camera.Eye.Z < Lia.Floor) return;
        var lift = 5 + 0.0025f * Vector3.Distance(camera.Eye, new(Lia.Rock.X, Lia.Rock.Y, Lia.Floor));
        Corner C(int k, int row) => At(OnPlaza(k % sides * MathF.Tau / sides, Lia.FloorFrom + (Lia.FloorTo - Lia.FloorFrom) * row / rows, lift), colour, much * (row switch { 0 => 1, 1 => 0.62f, 2 => 0.28f, _ => 0 }));
        for (var k = 0; k < sides; k++)
            if (camera.Sees(OnPlaza((k + 0.5f) * MathF.Tau / sides, 2300, 0), 700)) for (var row = 0; row < rows; row++) Four(C(k, row), C(k, row + 1), C(k + 1, row + 1), C(k + 1, row));
    }

    // Tongues of fire that lick up around the rock
    private void Flames(Camera camera, double time, float much)
    {
        const int many = 110;
        for (var i = 0; i < many; i++)
        {
            var (out_, _) = Spread(i, many);
            var u = Weather.Unit(Weather.Mix(i, 531));
            var life = 0.9 + 0.7 * u;
            var age = (float)(time / life + u * 7) % 1;
            var foot = Lia.Rock + out_ * (Lia.RockSize * 0.93f);
            var way = foot - camera.Eye;
            if (Vector3.Dot(out_, way) > 0.35f * way.Length() || !camera.Sees(foot, 900)) continue;   // behind the rock
            var tall = (330 + 420 * u) * (0.35f + 0.65f * MathF.Sin(age * MathF.PI)) * (0.7f + 0.6f * MathF.Max(0, out_.Z + 0.3f));
            var lean = Vector3.Normalize(out_ * 0.55f + Vector3.UnitZ * 0.95f + Blows * 0.55f);
            var side = Vector3.Normalize(Vector3.Cross(lean, way)) * (95 + 90 * u);
            var light = much * 0.62f * MathF.Sin(age * MathF.PI);
            var tip = foot + lean * tall + side * (0.8f * MathF.Sin(age * 5 + i));
            var (hot, red) = (new Vector3(1, 0.70f, 0.26f), new Vector3(1, 0.26f, 0.06f));
            Corner root = At(foot - lean * 60, red, 0), heart = At(foot + lean * (tall * 0.28f), hot, light), left = At(foot + lean * (tall * 0.18f) - side, red, 0), right = At(foot + lean * (tall * 0.18f) + side, red, 0), end = At(tip, red, 0);
            Corners.AddRange([heart, left, root, heart, root, right, heart, right, end, heart, end, left]);
        }
    }

    // Evenly over a ball
    private static (Vector3 Way, float Around) Spread(int i, int many)
    {
        var z = 1 - 2 * (i + 0.5f) / many;
        var around = i * 2.39996f;
        var (s, c) = MathF.SinCos(around);
        return (new(c * MathF.Sqrt(1 - z * z), s * MathF.Sqrt(1 - z * z), z), around);
    }

    private static readonly Vector3[] EmberColours = [new(1, 0.62f, 0.20f), new(1, 0.42f, 0.10f), new(1, 0.80f, 0.38f), new(1, 0.30f, 0.08f)];
    private void Embers(Camera camera, double time, float much, int round, int room)
    {
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, 540 + k));
        static double Gone(double now) => now * 330 + 210 / 0.42 * Math.Sin(now * 0.42 % (2 * Math.PI)) * 0.55 + 210 / 1.13 * Math.Sin(now * 1.13 % (2 * Math.PI)) * 0.45;    // gusts
        var most = Corners.Count + room;
        Everywhere(camera, round, 900 * much * (round == 0 ? 0.7f : 1), 541, 2100, 1100, time, (now, i, b, h) =>
        {
            var (t, gone, u) = ((float)(now % 36000), Gone(now), 0.7f + 0.3f * MathF.Floor(3 * U(i, 2)));
            return new((float)(gone * u * Blows.X % b) + 46 * MathF.Sin(t * (1.3f + u) + i), (float)(gone * u * Blows.Y % b) + 46 * MathF.Cos(t * (1.1f + u) + 2 * i), 40 * MathF.Sin(t * (1.7f + U(i, 3)) + 3 * i) + (float)(now * (45 + 70 * U(i, 4)) % h));
        }, (i, at, far, seen) =>
        {
            if (Corners.Count > most - 27) return;
            var t = (float)(time % 36000);
            var glow = 0.62f + 0.38f * MathF.Sin(t * (3 + 5 * U(i, 5)) + i);
            Spark(camera, at, far, EmberColours[i % 4], MathF.Max(2.4f + 3.6f * U(i, 6), far * 0.0025f), seen * glow * Math.Clamp((far - 60) / 120, 0, 1), i % 3 == 0 && round < 2);
        });
        if (round != 0) return;
        // and out of the rock itself, blown away over the town
        for (var i = 0; i < 230 && LiaRoom > 60; i++)
        {
            var life = 7 + 6 * U(i, 7);
            var age = (float)((time / life + U(i, 8)) % 1);
            var (out_, _) = Spread(i * 7 % 230, 230);
            Vector3 On(float a) => Lia.Rock + out_ * (Lia.RockSize * (0.95f + 0.5f * a)) + Blows * (4200 * a * a * (0.6f + 0.6f * U(i, 9))) + new Vector3(90 * MathF.Sin(a * 9 + i), 90 * MathF.Cos(a * 8 + 2 * i), (900 + 1300 * U(i, 10)) * a);
            var at = On(age);
            var far = Vector3.Dot(at - camera.Eye, camera.Ahead);
            if (far < 80 || !camera.Sees(at, 60)) continue;
            var from = Corners.Count;
            Spark(camera, at, far, EmberColours[i % 4], MathF.Max(9 + 13 * U(i, 11), far * 0.0024f), much * MathF.Min(1, age * 9) * (1 - age * age) , far < 5000);
            Moved(from, On(age) - On(age - (float)(Step / life)));
        }
    }

    // A small bright spot, with or without a glow around it
    private void Spark(Camera camera, Vector3 at, float far, Vector3 colour, float size, float light, bool glows)
    {
        if (light < 0.02f) return;
        size = MathF.Min(size, MathF.Max(far * 0.0055f, 1));               // right before the eye it would be a big square
        if (glows)
        {
            Corner G(int k) { var (s, c) = MathF.SinCos(k * MathF.Tau / 6); return At(at + (camera.Right * c + camera.Up * s) * (size * 5), colour, 0); }
            var middle = At(at, colour, light * 0.34f);
            for (var k = 0; k < 6; k++) Corners.AddRange([middle, G(k), G(k + 1)]);
        }
        var (r, u, hot) = (camera.Right * size, camera.Up * size, colour * 0.45f + new Vector3(0.58f, 0.50f, 0.34f));
        Four(At(at - r, hot, light), At(at + u, hot, light), At(at + r, hot, light), At(at - u, hot, light));
    }

    // Motes of gold light that rise from the whole town into the sky
    private void Motes(Camera camera, double time, float much, int round, int room)
    {
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, 560 + k));
        var most = Corners.Count + room;
        Everywhere(camera, round, 300 * much, 561, 2100, 1400, time, (now, i, b, h) =>
        {
            var t = (float)(now % 36000);
            return new(34 * MathF.Sin(t * (0.35f + 0.3f * U(i, 2)) + i), 34 * MathF.Cos(t * (0.3f + 0.3f * U(i, 3)) + 2 * i), (float)(now * (38 + 46 * U(i, 4)) % h));
        }, (i, at, far, seen) =>
        {
            if (Corners.Count > most - 27) return;
            var glow = 0.6f + 0.4f * MathF.Sin((float)(time % 36000) * (0.8f + U(i, 5)) + i);
            Spark(camera, at, far, i % 5 == 0 ? new(0.70f, 1, 0.82f) : new(1, 0.86f, 0.50f), MathF.Max(2.4f + 3 * U(i, 6), far * 0.0022f), 0.95f * seen * glow * Math.Clamp((far - 80) / 160, 0, 1), true);
        });
        if (round != 2) return;
        for (var i = 0; i < 220 && LiaRoom > 60; i++)                     // around the rock and on up, as far as the aurora
        {
            var life = 26 + 14 * U(i, 7);
            var age = (float)((time / life + U(i, 8)) % 1);
            Vector3 On(float a) { var (s, c) = MathF.SinCos(U(i, 9) * MathF.Tau + a * 2.4f); var r = 1250 + 1500 * U(i, 10) * (1 - 0.5f * a); return new(Lia.Rock.X + c * r, Lia.Rock.Y + s * r, Lia.Floor + 11500 * a); }
            var at = On(age);
            var far = Vector3.Dot(at - camera.Eye, camera.Ahead);
            if (far < 80 || !camera.Sees(at, 90)) continue;
            var from = Corners.Count;
            Spark(camera, at, far, new(1, 0.88f, 0.55f), MathF.Max(8 + 9 * U(i, 11), far * 0.0022f), 0.9f * much * MathF.Min(1, age * 8) * MathF.Min(1, (1 - age) * 3), far < 7000);
            Moved(from, On(age) - On(age - (float)(Step / life)));
        }
    }

    // The wet stones of the plaza: the lanterns and the rock shine back from them, and every drop leaves a ring
    private void Wet(Camera camera, float much, float flash)
    {
        if (camera.Eye.Z < Lia.Floor + 20) return;
        // a strip on the floor from a place towards the eye
        void Shine(Vector2 from, float lang, float wide, Vector3 colour, float light)
        {
            var to = new Vector2(camera.Eye.X, camera.Eye.Y) - from;
            var far = to.Length();
            if (far < 150 || light < 0.01f) return;
            to /= far;
            var side = new Vector2(-to.Y, to.X);
            const int steps = 7;
            Corner C(int step, int x)
            {
                var k = step / (float)steps;
                var p = from + to * (MathF.Min(lang, far * 0.8f) * k) + side * (x * wide * (0.6f + 0.6f * k));
                var r = Vector2.Distance(p, new(Lia.Rock.X, Lia.Rock.Y));
                var on = Math.Clamp((r - Lia.FloorFrom) / 90, 0, 1) * Math.Clamp((Lia.FloorTo - r) / 90, 0, 1);
                return At(new(p, Lia.Floor + 7 + far * 0.002f), colour, x == 0 ? light * on * MathF.Min(1, k * 5 + 0.2f) * (1 - k) * (0.85f + 0.15f * MathF.Sin(step * 2.6f + from.X)) : 0);
            }
            for (var s = 0; s < steps; s++) { Four(C(s, -1), C(s, 0), C(s + 1, 0), C(s + 1, -1)); Four(C(s, 0), C(s, 1), C(s + 1, 1), C(s + 1, 0)); }
        }
        var hub = new Vector2(Lia.Rock.X, Lia.Rock.Y);
        var eye = new Vector2(camera.Eye.X, camera.Eye.Y) - hub;
        if (eye.Length() > Lia.FloorFrom && camera.Sees(new(hub, Lia.Floor), 3000)) Shine(hub + Vector2.Normalize(eye) * Lia.FloorFrom, 1300, 620, Vector3.Lerp(new(1, 0.50f, 0.18f), new(0.75f, 0.82f, 1), flash), much * (0.34f + 0.3f * flash));
        foreach (var l in Lia.Lanterns)
            if (l.Z > 2190 && camera.Sees(l, 700)) { var p = new Vector2(l.X, l.Y); var out_ = p - hub; Shine(out_.Length() > Lia.FloorTo - 60 ? hub + Vector2.Normalize(out_) * (Lia.FloorTo - 60) : p, 620, 46, new(0.34f, 0.72f, 1), much * 0.62f); }
    }

    private void DropRings(Camera camera, double time, float much, Vector3 colour)
    {
        const int many = 900, sides = 7;
        for (var i = 0; i < many && LiaRoom > 9000; i++)
        {
            var every = 0.75 + 0.4 * Weather.Unit(Weather.Mix(i, 571));
            var count = Math.Floor(time / every + i * 0.37);
            var age = (float)(time / every + i * 0.37 - count);
            float U(int k) => Weather.Unit(Weather.Mix((long)count * 1000 + i, 572 + k));
            var r = MathF.Sqrt(Lia.FloorFrom * Lia.FloorFrom + U(0) * (Lia.FloorTo * Lia.FloorTo - Lia.FloorFrom * Lia.FloorFrom));
            var at = OnPlaza(U(1) * MathF.Tau, r, 6);
            var far = Vector3.Distance(at, camera.Eye);
            if (far > 2300 || far < 90 || U(2) > much || !camera.Sees(at, 40)) continue;
            at.Z += far * 0.0015f;
            var (wide, light) = (5 + 26 * age, 0.42f * (1 - age) * Math.Clamp((2300 - far) / 900, 0, 1));
            var thick = MathF.Max(1.6f, far * 0.0015f);
            Corner C(int k, float w) { var (s, c) = MathF.SinCos(k * MathF.Tau / sides); return At(at + new Vector3(c * w, s * w, 0), colour, light); }
            for (var k = 0; k < sides; k++) Four(C(k, wide), C(k, wide + thick), C(k + 1, wide + thick), C(k + 1, wide));
        }
    }

    // Rain that hits the hot rock hisses up as steam: small white bursts all over it, and big soft clouds that rise
    private void Steam(Camera camera, double time, float much, float flash)
    {
        DropRings(camera, time, much, new(0.62f, 0.72f, 0.86f));
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, 580 + k));
        const int many = 46, sides = 9;
        var puffs = new List<(float Far, Vector3 At, float Size, float Light, float Age, Vector3 By)>();
        for (var i = 0; i < many; i++)
        {
            var life = 6.5 + 4 * U(i, 1);
            var age = (float)((time / life + U(i, 2)) % 1);
            var (s, c) = MathF.SinCos(i * 2.39996f);
            var off = MathF.Sqrt((i + 0.5f) / many);
            var top = Lia.RockSize * MathF.Sqrt(MathF.Max(0.02f, 1 - off * off * 0.96f));
            Vector3 On(float a) => Lia.Rock + new Vector3(c * off * Lia.RockSize * (0.98f + 0.25f * a), s * off * Lia.RockSize * (0.98f + 0.25f * a), top * 0.98f + 2700 * a * (0.7f + 0.5f * U(i, 3))) + Blows * (620 * a * a);
            var at = On(age);
            var size = 300 + 820 * age;
            if (!camera.Sees(at, size)) continue;
            puffs.Add((Vector3.DistanceSquared(at, camera.Eye), at, size, much * 0.46f * MathF.Min(1, age * 7) * (1 - age) * (1 - 0.25f * age), age, On(age) - On(age - (float)(Step / life))));
        }
        foreach (var p in puffs.OrderByDescending(p => p.Far))
        {
            // lit by the rock from below, grey higher up
            var colour = Vector3.Lerp(new(0.90f, 0.62f, 0.44f), new(0.40f, 0.44f, 0.52f), MathF.Min(1, p.Age * 1.7f)) + new Vector3(0.4f) * flash;
            var from = Corners.Count;
            Corner C(int k, float r, float a) { var (s, c) = MathF.SinCos(k % sides * MathF.Tau / sides + p.Age); return At(p.At + (camera.Right * c + camera.Up * s) * (p.Size * r * (1 + 0.14f * MathF.Sin(k % sides * 2.4f + p.Size))), colour, a); }
            var middle = At(p.At, colour, p.Light);
            for (var k = 0; k < sides; k++) { Corners.AddRange([middle, C(k, 0.5f, p.Light * 0.66f), C(k + 1, 0.5f, p.Light * 0.66f)]); Four(C(k, 0.5f, p.Light * 0.66f), C(k, 1, 0), C(k + 1, 1, 0), C(k + 1, 0.5f, p.Light * 0.66f)); }
            Moved(from, p.By);
        }
        for (var i = 0; i < 150; i++)
        {
            var every = 0.5 + 0.4 * U(i, 5);
            var count = Math.Floor(time / every + U(i, 6));
            var age = (float)(time / every + U(i, 6) - count);
            var (way, _) = Spread((int)(Weather.Mix((long)count, 590 + i) % 300), 600);      // the upper half
            var at = Lia.Rock + way * (Lia.RockSize * (1 + 0.12f * age));
            if (Weather.Unit(Weather.Mix(i, 589)) > much || Vector3.Dot(way, at - camera.Eye) > 0 || !camera.Sees(at, 80)) continue;
            var (size, light) = (16 + 46 * age, 0.50f * (1 - age));
            var (r, u, tone) = (camera.Right * size, camera.Up * size, new Vector3(1, 0.86f, 0.74f));
            var heart = At(at, tone, light);
            Corner a = At(at - r, tone, 0), b = At(at + u, tone, 0), d = At(at + r, tone, 0), e = At(at - u, tone, 0);
            Corners.AddRange([heart, a, b, heart, b, d, heart, d, e, heart, e, a]);
        }
    }

    // A jagged line of light
    private void Arc(Camera camera, Vector3 a, Vector3 b, float wide, Vector3 colour, float light, Vector3 hot)
    {
        var side = Vector3.Cross(b - a, (a + b) / 2 - camera.Eye);
        if (side.LengthSquared() < 1) return;
        side = Vector3.Normalize(side) * MathF.Max(wide, Vector3.Distance((a + b) / 2, camera.Eye) * 0.0011f);
        Corner S(Vector3 at, float x, Vector3 c, float l) => At(at + side * x, c, l);
        Four(S(a, -9, colour, 0), S(a, 0, colour, light * 0.34f), S(b, 0, colour, light * 0.34f), S(b, -9, colour, 0));
        Four(S(a, 0, colour, light * 0.34f), S(a, 9, colour, 0), S(b, 9, colour, 0), S(b, 0, colour, light * 0.34f));
        Four(S(a, -1, hot, light), S(a, 1, hot, light), S(b, 1, hot, light), S(b, -1, hot, light));
    }

    // The bolt: out of the clouds into the rock, with side arms, and sparks that run over the stone
    private void Struck(Camera camera, ulong seed, float much, float bright, float age)
    {
        float U(int k) => Weather.Unit(Weather.Mix((long)(seed >> 1), k));
        var light = much * MathF.Min(1, bright * 1.35f);
        var (cold, hot) = (new Vector3(0.56f, 0.64f, 1), new Vector3(0.95f, 0.96f, 1));
        var hit = Lia.Rock + Vector3.Normalize(new(U(1) - 0.5f, U(2) - 0.5f, 0.85f)) * (Lia.RockSize * 0.97f);
        var from = Lia.Rock + new Vector3(5200 * (U(3) - 0.5f), 5200 * (U(4) - 0.5f), 6200);
        void Run(Vector3 a, Vector3 end, int steps, float wild, float wide, int dice, bool arms)
        {
            for (var k = 1; k <= steps; k++)
            {
                var part = 1f / (steps - k + 1);
                var b = a + (end - a) * part + (k == steps ? Vector3.Zero : new Vector3(U(dice + 3 * k) - 0.5f, U(dice + 3 * k + 1) - 0.5f, 0.5f * (U(dice + 3 * k + 2) - 0.5f)) * wild);
                Arc(camera, a, b, wide * (arms ? 1 : 1 - 0.7f * k / steps), cold, light * (arms ? k == 1 ? 0.5f : 1 : 0.75f), hot);
                if (arms && k is 4 or 7 or 9 && arms) Run(b, b + new Vector3(1500 * (U(dice + 80 + k) - 0.5f) * 2, 1500 * (U(dice + 90 + k) - 0.5f) * 2, -900 - 500 * U(dice + 95 + k)), 6, 330, wide * 0.5f, 200 + 50 * k, false);
                a = b;
            }
        }
        if (camera.Sees((from + hit) / 2, 4200)) Run(from, hit, 14, 620, 34, 10, true);
        for (var i = 0; i < 7; i++)                                       // over the rock, from where it hit
        {
            var at = Vector3.Normalize(hit - Lia.Rock);
            for (var k = 0; k < 5; k++)
            {
                var to = Vector3.Normalize(at + new Vector3(U(500 + 40 * i + 3 * k) - 0.5f, U(501 + 40 * i + 3 * k) - 0.5f, U(502 + 40 * i + 3 * k) - 0.75f) * 0.75f);
                if (age < 0.9f && Vector3.Dot(to, Lia.Rock - camera.Eye) < 0) Arc(camera, Lia.Rock + at * (Lia.RockSize * 1.05f), Lia.Rock + to * (Lia.RockSize * 1.05f), 5, cold, light * 0.8f * (1 - k / 6f), hot);
                at = to;
            }
        }
    }

    private void Lanterns(Camera camera, double time, float much, float size, float mist, float fades)
    {
        const int sides = 10;
        if ((much *= GlowMuch) <= 0) return;
        foreach (var at0 in Lia.Lanterns.OrderByDescending(l => Vector3.DistanceSquared(l, camera.Eye)))
        {
            var at = at0 + new Vector3(0, 0, 44);
            var way = at - camera.Eye;
            var far = way.Length();
            if (far < 50 || !camera.Facing(way / far, 0.05f + size / far)) continue;
            var light = much * Math.Clamp((far - 50) / 150, 0, 1) * (1 - mist + mist * MathF.Max(0.14f, MathF.Exp(-MathF.Max(0, far - 500) / (0.45f * fades))));
            var nearer = MathF.Min(far * 0.4f, size * 0.3f);
            var middle = at - way * (nearer / far);
            var wide = (size + far * 0.004f) * (1 - nearer / far);
            Corner C(int k, float r, float a) { var (s, c) = MathF.SinCos(k * MathF.Tau / sides); return At(middle + (camera.Right * c + camera.Up * s) * (wide * r), Vector3.Lerp(new(0.22f, 0.60f, 1), new(0.80f, 0.94f, 1), a), a * light); }
            for (var k = 0; k < sides; k++) { Corners.AddRange([C(k, 0, 1), C(k, 0.16f, 0.52f), C(k + 1, 0.16f, 0.52f)]); Four(C(k, 0.16f, 0.52f), C(k, 0.45f, 0.17f), C(k + 1, 0.45f, 0.17f), C(k + 1, 0.16f, 0.52f)); Four(C(k, 0.45f, 0.17f), C(k, 1, 0), C(k + 1, 1, 0), C(k + 1, 0.45f, 0.17f)); }
        }
    }

    // Glowing rocks that burn up over the city, all of them flying the same way, now and then a big one that is seen for longer
    private void Burning(Town town, Camera camera, double time, Air air, float much)
    {
        const int streams = 170;
        var turn = air.Now == Look.StarRain ? air.Turn : air.Turn - 1;
        var (sin, cos) = MathF.SinCos(Weather.Unit(Weather.Mix(turn, 601)) * MathF.Tau);
        var wind = Vector3.Normalize(new(cos, sin, -0.55f));
        for (var stream = 0; stream < streams; stream++)
        {
            var big = stream < 9;
            var every = big ? 9 + 0.7 * stream : 3.1 + 0.011 * stream;
            var count = (long)Math.Floor(time / every);
            float U(int k) => Weather.Unit(Weather.Mix(count * streams + stream, 610 + k));
            if (U(0) > much * 0.9f) continue;
            var length = big ? 3.2f + 1.2f * U(1) : 1.0f + 0.8f * U(1);
            var t = (float)((time - count * every - (every - length) * U(2)) / length);
            if (t is <= 0 or >= 1) continue;
            var from = Direction(U(3) * MathF.Tau, 0.24f + 0.85f * U(4));
            var run = wind - from * Vector3.Dot(wind, from);
            if (run.LengthSquared() < 0.05f) continue;
            run = Vector3.Normalize(run) * (big ? 0.62f + 0.3f * U(5) : 0.28f + 0.30f * U(5));
            Streak(town, camera, from, run, t, (float)(Step / length), much * (big ? 1 : 0.65f + 0.35f * U(6)), false, new(1, 0.42f, 0.10f), big ? 4.2f : 1.9f);
            // its glowing head
            var way = town.Pin(camera.Eye, Vector3.Normalize(from + run * t));
            if (way.Z < town.Low || !camera.Facing(way, 0.05f)) continue;
            var far = 0.90f * town.ToSky(camera.Eye, way);
            var (at, first) = (camera.Eye + way * far, Corners.Count);
            var (light, wide) = (much * MathF.Min(1, MathF.Min(t / 0.15f, (1 - t) / 0.35f)), far * (big ? 0.0062f : 0.0028f));
            Spark(camera, at, far, new(1, 0.62f, 0.24f), wide, light, true);
            var was = town.Pin(camera.Eye, Vector3.Normalize(from + run * (t - (float)Step / length)));
            Moved(first, at - camera.Eye - was * (0.90f * town.ToSky(camera.Eye, was)));
        }
    }

    // Rings of light that run over the sky from where the beam meets it
    private void SkyRings(Town town, Camera camera, (float Charge, float Beam, float Since) shot, float much)
    {
        const int sides = 40;
        var zenith = Vector3.Normalize(new Vector3(Lia.Rock.X, Lia.Rock.Y, 17800) - new Vector3(town.Middle, 300));
        var (right, up) = Frame(zenith);
        Corner C(int k, float angle, Vector3 colour, float a) { var (s, c) = MathF.SinCos(k * MathF.Tau / sides); var (hi, lo) = MathF.SinCos(angle); return OnSky(town, camera, zenith * lo + (right * c + up * s) * hi, colour, a * Math.Clamp((zenith * lo + (right * c + up * s) * hi).Z * 6, 0, 1), 0.95f); }
        void Band(float from, float middle, float to, float light)
        {
            var colour = new Vector3(0.42f, 0.70f, 1);
            for (var k = 0; k < sides; k++) { Four(C(k, from, colour, 0), C(k, middle, colour, light), C(k + 1, middle, colour, light), C(k + 1, from, colour, 0)); Four(C(k, middle, colour, light), C(k, to, colour, 0), C(k + 1, to, colour, 0), C(k + 1, middle, colour, light)); }
        }
        if (shot.Beam > 0.01f) { Band(0, 0.03f, 0.55f, 0.75f * much * shot.Beam); Band(0, 0.02f, 0.13f, 0.9f * much * shot.Beam); }
        for (var i = 0; i < 6; i++)
        {
            var age = (shot.Since - 0.35f - 1.5f * i) / 7;
            if (age is <= 0 or >= 1) continue;
            var at = 0.05f + 1.42f * age;
            Band(at - 0.10f, at, at + 0.035f, much * 0.42f * (1 - age) * MathF.Min(1, age * 8));
        }
    }

    // The rock gathers light, then sends it straight up without a sound
    private void Cannon(Town town, Camera camera, double time, (float Charge, float Beam, float Since) shot, float much)
    {
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, 640 + k));
        var blue = new Vector3(0.36f, 0.66f, 1);
        var gathers = shot.Since < 0 ? Math.Clamp(shot.Charge * 2.2f, 0, 1) : 0;
        // rings that close in on the rock
        void Ring(float r, float high, float thick, float light)
        {
            const int sides = 40;
            var at = Lia.Rock + new Vector3(0, 0, high);
            if (light < 0.01f || !camera.Sees(at, r + thick)) return;
            Corner C(int k, float w, float z, float a) { var (s, c) = MathF.SinCos(k * MathF.Tau / sides); return At(at + new Vector3(c * w, s * w, z), blue, a); }
            for (var k = 0; k < sides; k++)
            {
                Four(C(k, r - thick, 0, 0), C(k, r, 0, light), C(k + 1, r, 0, light), C(k + 1, r - thick, 0, 0)); Four(C(k, r, 0, light), C(k, r + thick * 0.4f, 0, 0), C(k + 1, r + thick * 0.4f, 0, 0), C(k + 1, r, 0, light));
                Four(C(k, r, -thick * 0.35f, 0), C(k, r, 0, light), C(k + 1, r, 0, light), C(k + 1, r, -thick * 0.35f, 0)); Four(C(k, r, 0, light), C(k, r, thick * 0.35f, 0), C(k + 1, r, thick * 0.35f, 0), C(k + 1, r, 0, light));
            }
        }
        for (var i = 0; i < 3 && gathers > 0; i++)
        {
            var age = (float)((time / 3.6 + i / 3.0) % 1);
            Ring(3400 - 2350 * age * age, 0, 170, much * gathers * 0.55f * MathF.Min(1, age * 4) * MathF.Min(1, (1 - age) * 6));
        }
        // sparks that are drawn in
        for (var i = 0; i < 260 && gathers > 0; i++)
        {
            if (U(i, 1) > gathers) continue;
            var life = 2.6 + 2 * U(i, 2);
            var age = (float)((time / life + U(i, 3)) % 1);
            var (way, _) = Spread(i, 260);
            Vector3 On(float a)
            {
                var (s, c) = MathF.SinCos(1.9f * a * a);
                return Lia.Rock + new Vector3(way.X * c - way.Y * s, way.X * s + way.Y * c, way.Z * 0.8f) * (Lia.RockSize + 3300 * (0.5f + 0.5f * U(i, 4)) * (1 - a * a));
            }
            var at = On(age);
            if (at.Z < Lia.Floor + 100 || !camera.Sees(at, 80)) continue;
            var from = Corners.Count;
            var tail = On(MathF.Max(0, age - 0.05f));
            var light = much * MathF.Min(1, age * 5);
            var far = Vector3.Distance(at, camera.Eye);
            var side = Vector3.Cross(at - tail, at - camera.Eye);
            if (side.LengthSquared() < 1) continue;
            side = Vector3.Normalize(side) * MathF.Max(9, far * 0.0018f);
            Corners.AddRange([At(tail, blue, 0), At(at - side, new(0.80f, 0.92f, 1), light), At(at + side, new(0.80f, 0.92f, 1), light)]);
            Moved(from, On(age) - On(age - (float)(Step / life)));
        }
        if (shot.Since > 0 && shot.Since < 3.2f)                          // the moment it fires
        {
            var age = shot.Since / 3.2f;
            Ring(1000 + 9500 * MathF.Sqrt(age), 0, 420 + 700 * age, much * 0.65f * (1 - age) * (1 - age));
        }
        if (shot.Beam < 0.01f) return;
        // the beam: it always shows its broad side, and the rock hides where it starts
        var top = 0.93f * town.ToSky(Lia.Rock, Vector3.UnitZ) + Lia.Rock.Z;
        var across = Vector3.Cross(Vector3.UnitZ, Lia.Rock - camera.Eye);
        if (across.LengthSquared() < 1) return;
        across = Vector3.Normalize(across);
        const int rows = 10;
        ReadOnlySpan<(float Wide, float Light, float White)> layers = [(1900, 0.26f, 0), (820, 0.55f, 0.15f), (330, 0.98f, 0.85f)];
        foreach (var (wide, strong, white) in layers)
        {
            Corner C(int row, float x)
            {
                var k = row / (float)rows;
                var wave = 1 + 0.10f * MathF.Sin((float)(time * 9 % Math.Tau) - row * 1.3f) + 0.05f * MathF.Sin((float)(time * 23 % Math.Tau) - row * 2.1f);
                var w = wide * wave * (0.25f + 0.75f * shot.Beam) * (1 + 0.35f * MathF.Max(0, k - 0.8f) * 5);
                return At(new Vector3(Lia.Rock.X, Lia.Rock.Y, Lia.Rock.Z + (top - Lia.Rock.Z) * k) + across * (x * w), Vector3.Lerp(blue, Vector3.One, white), MathF.Abs(x) > 0.9f ? 0 : much * shot.Beam * strong * (x == 0 ? 1 : 0.8f));
            }
            for (var row = 0; row < rows; row++)
            {
                ReadOnlySpan<float> xs = [-1, -0.45f, 0, 0.45f, 1];
                for (var x = 0; x < 4; x++) Four(C(row, xs[x]), C(row, xs[x + 1]), C(row + 1, xs[x + 1]), C(row + 1, xs[x]));
            }
        }
        for (var i = 0; i < 90; i++)                                      // light that shoots up along it
        {
            var age = (float)((time / (0.9 + 0.6 * U(i, 6)) + U(i, 7)) % 1);
            var (s, c) = MathF.SinCos(U(i, 8) * MathF.Tau + age * 3);
            var at = Lia.Rock + new Vector3(c, s, 0) * (420 + 700 * U(i, 9)) + new Vector3(0, 0, 500 + 11000 * age);
            var far = Vector3.Distance(at, camera.Eye);
            if (!camera.Sees(at, 400)) continue;
            var side = across * MathF.Max(9, far * 0.0014f);
            Corners.AddRange([At(at - new Vector3(0, 0, 620), blue, 0), At(at - side, Vector3.One, much * shot.Beam * (1 - age)), At(at + side, Vector3.One, much * shot.Beam * (1 - age))]);
        }
    }
}
