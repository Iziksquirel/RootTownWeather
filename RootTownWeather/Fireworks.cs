using System.Numerics;

namespace RootTownWeather;

/// <summary>One shell: when it bursts, where in the sky, which sign it becomes (-1 = none, only a round burst), how big it is (0 to 1), and a number of its own. Many = one of so many at once that it has fewer sparks. Year = one of the New Year's.</summary>
public readonly record struct Shell(double Bursts, Vector3 Way, int Sign, float Big, ulong Seed, bool Many = false, bool Year = false);

/// <summary>New Year's fireworks over the towns that have a side for them, Town.Fires: shells of all sizes that rise from the horizon and burst into the six element signs, the heart and the body of the STATUS page, the
/// signs of the four root towns, and a Grunty's head. Each show ends with a finale. Their sound is in Crackle.cs, and Berth.cs keeps the airships out of their way.</summary>
public sealed partial class Sky
{
    private const int Places = 8, FireworkCorners = 16000;
    /// <summary>How long a shell rises, and how long its sparks burn, in seconds.</summary>
    public const float Rise = 1.7f, Burn = 4.8f;
    /// <summary>The year begins with a volley of big ones side by side, let off at midnight. For so many seconds nothing else is.</summary>
    public const double Volley = 5;
    /// <summary>How long the finale is that ends each show, and how often it comes when only that was picked.</summary>
    public const double FinaleLasts = 150, FinaleEvery = 165;
    private static readonly int[] Sparks = [56, 78, 100, 120];
    private static readonly Lazy<Vector2[][][]> SparkPlaces = new(() => [.. Sparks.Select(n => Shapes.Select(s => Along(s, s.Name == "Grunty" ? n * 7 / 5 : n)).ToArray())]);

    // As many places along a sign's lines, evenly
    private static Vector2[] Along(Shape s, int many)
    {
        float Long(int l) => Vector2.Distance(s.Stars[s.Lines[l].A], s.Stars[s.Lines[l].B]);
        var whole = Enumerable.Range(0, s.Lines.Length).Sum(Long);
        var at = new Vector2[many];
        var (i, before) = (0, 0f);
        for (var k = 0; k < many; k++)
        {
            var want = whole * k / many;
            while (i < s.Lines.Length - 1 && before + Long(i) < want) before += Long(i++);
            at[k] = Vector2.Lerp(s.Stars[s.Lines[i].A], s.Stars[s.Lines[i].B], Math.Clamp((want - before) / Long(i), 0, 1));
        }
        return at;
    }

    // Where they are, seen from the town's middle: a = from right to left, u = from low to high, both 0 to 1. In Carmina that part of the sky is open from the gate and the whole southern square, and at the end of the main street
    private static Vector3 Over(Town town, float a, float u)
    {
        var (sin, cos) = MathF.SinCos(town.Fires!.Value + town.FiresWide * (2 * a - 1));
        var (high, flat) = MathF.SinCos(0.27f + 0.40f * u + town.FiresUp);
        return new(cos * flat, sin * flat, high);
    }

    private readonly record struct Cue(double Before, float A, float U, int Sign, float Big);
    // The finale, by how long before the end each one bursts: more and more of them, then the six elements in a row, then the towns' signs over the heart, the Grunty and the body, and a last barrage. All are out at the end
    private static readonly Lazy<Cue[]> Finale = new(() =>
    {
        static float U(int k, int n) => Weather.Unit(Weather.Mix(k, 560 + n));
        ReadOnlySpan<int> places = [0, 5, 2, 7, 4, 1, 6, 3];
        var (all, k) = (new List<Cue>(), 0);
        for (var before = FinaleLasts - Rise - 0.3; before > 23; k++)
        {
            var place = places[k % Places];
            all.Add(new(before, (place / 2 + 0.5f) / 4 + 0.10f * (U(k, 0) - 0.5f), 0.12f + 0.72f * (place % 2) + 0.16f * (U(k, 1) - 0.5f), k * 5 % Shapes.Length, 0.40f + 0.60f * U(k, 2)));
            if (k % 2 == 1) all.Add(new(before - 0.5, U(k, 3), U(k, 4), -1, 0.35f + 0.65f * U(k, 5)));
            before -= 0.78 + 0.62 * (before - 23) / (FinaleLasts - 23);
        }
        for (var i = 0; i < 6; i++) all.Add(new(17.5 - 0.28 * i, 0.03f + 0.188f * i, i % 2 == 0 ? 0.22f : 0.62f, i, 0.72f));
        for (var i = 0; i < 9; i++) all.Add(new(15.6 - 0.55 * i, (i * 4 % 9 + 0.5f) / 9, 0.2f + 0.8f * U(i, 8), -1, 0.4f + 0.5f * U(i, 9)));
        for (var i = 0; i < 4; i++) all.Add(new(10.4 - 0.25 * i, 0.94f - 0.293f * i, 0.92f, 8 + i, 0.66f));      // Delta is on the left
        all.Add(new(9.3, 0.82f, 0.10f, 6, 0.75f)); all.Add(new(9.1, 0.18f, 0.10f, 7, 0.75f)); all.Add(new(8.8, 0.50f, 0.12f, 12, 1));
        for (var i = 0; i < 16; i++) all.Add(new(6.6 - 0.29 * i, (i * 7 % 16 + 0.5f) / 16, 0.1f + 0.9f * U(i, 6), -1, 0.55f + 0.45f * U(i, 7)));
        return [.. all];
    });

    /// <summary>The shells that burst between two moments, by the clock alone. Each place in the sky has one after the other.</summary>
    public static IEnumerable<Shell> Shells(Town town, Air air, double from, double to)
    {
        if (town.Slum && air.Much(Look.SquareFireworks) > 0.3f) foreach (var shell in Slum.Shells(air, from, to)) yield return shell;
        if (town.Fires == null || air.Now != Look.Fireworks && air.Was != Look.Fireworks) yield break;
        var midnight = Weather.NewYear * Weather.Turn;
        if (!air.Again && from < midnight + Volley && to > midnight)
            for (var k = 0; k < 8; k++)
            {
                var bursts = midnight + Rise + 0.35 * k;
                if (bursts >= from && bursts < to) yield return new(bursts, Over(town, (k * 3 % 8 + 0.5f) / 8, k * 3 % 2 == 0 ? 0.15f : 0.78f), k, 0.85f, Weather.Mix(k, 508), true, true);
            }
        for (var end = air.Again ? Math.Ceiling(from / FinaleEvery) * FinaleEvery : air.End; end - FinaleLasts < to; end += FinaleEvery)
        {
            for (var k = 0; k < Finale.Value.Length; k++)
            {
                var cue = Finale.Value[k];
                var bursts = end - cue.Before;
                if (bursts >= from && bursts < to) yield return new(bursts, Over(town, cue.A, cue.U), cue.Sign, cue.Big, Weather.Mix((long)end + k, 509), true, true);
            }
            if (!air.Again) break;
        }
        for (var place = 0; place < Places; place++)
        {
            // neighbours take turns, so that a sign mostly goes out before the next one opens beside it
            var every = 9.0 + 0.31 * place;
            var first = every * (place * 3 % 8) / 8;
            for (var count = (long)Math.Floor((from - first - every) / every); first + count * every < to; count++)
            {
                float U(int k) => Weather.Unit(Weather.Mix(count * Places + place, 500 + k));
                var bursts = first + count * every + Rise + (every - Rise - Burn) * U(1) * 0.6f;
                if (bursts < from || bursts >= to || U(0) >= 0.90f * air.LetOff(bursts - Rise)) continue;     // the sky rests now and then
                var way = Over(town, (place / 2 + 0.5f) / 4 + 0.16f * (U(2) - 0.5f), 0.14f + 0.70f * (place % 2) + 0.26f * (U(3) - 0.5f));
                yield return new(bursts, way, (int)(U(6) * Shapes.Length) % Shapes.Length, MathF.Pow(U(5), 1.4f), Weather.Mix(count * Places + place, 507), Year: true);
            }
        }
    }

    /// <summary>How often there was no room for a spark: for the tests.</summary>
    public int NoRoom;

    private void Fireworks(Town town, Camera camera, double time, Air air, int room)
    {
        var most = Corners.Count + Math.Min(room, FireworkCorners);
        foreach (var shell in Shells(town, air, time - Burn, time + Rise))
        {
            var age = (float)(time - shell.Bursts);
            if (age >= 0) { Burst(town, camera, shell, age, most); continue; }
            // on its way up, slower and slower, a little aslant
            static float Up(float t) => 1 - (1 - t) * (1 - t);
            var (t, was) = (Up(1 + age / Rise), Up(MathF.Max(0, 1 + (age - (float)Step) / Rise)));
            var from = Direction(MathF.Atan2(shell.Way.Y, shell.Way.X) + 0.12f * (Weather.Unit(shell.Seed) - 0.5f), 0.05f);
            if (t > 0 && Corners.Count <= most - 36) Streak(town, camera, from, shell.Way - from, MathF.Min(t, 0.999f), t - was, 0.7f + 0.3f * shell.Big, false, new(1, 0.72f, 0.36f));
        }
    }

    private void Burst(Town town, Camera camera, Shell shell, float age, int most)
    {
        var (way, sign, size) = (town.Pin(camera.Eye, shell.Way), shell.Sign, 0.070f + 0.135f * shell.Big);
        var dot = 0.72f + 0.40f * shell.Big;
        if (!camera.Facing(way, size * 1.5f)) return;
        var (right, up) = Frame(way);
        var colour = Shapes[sign >= 0 ? sign : (int)(shell.Seed % (ulong)Shapes.Length)].Colour;
        var deep = colour * colour * (colour.X + colour.Y + colour.Z > 2.2f ? new Vector3(1.05f) : new Vector3(1.15f));       // a fuller colour for the glow
        var step = (float)Step;
        // the flash, and the light that hangs in the smoke behind the sparks
        if (Corners.Count > most - 180) { NoRoom++; return; }
        var flash = MathF.Exp(-age * 5);
        Glow(town, camera, way, right, up, size * (0.6f + 0.9f * MathF.Min(1, age * 4)), Vector3.Lerp(colour, Vector3.One, 0.5f * flash), 0.65f * flash + 0.24f * Math.Clamp((3.6f - age) / 2.4f, 0, 1));
        // they shoot out, stand still, then sink and go out one by one
        static float Out(float t) => 1 - MathF.Exp(-4.2f * MathF.Max(0, t));
        // a round burst of plain sparks behind the sign, that is gone while the sign still stands
        var plain = (int)((18 + 26 * shell.Big) * (shell.Many && sign >= 0 ? 0.5f : 1));
        if (age < 1.7f)
            for (var i = 0; i < plain && Corners.Count <= most - 3000; i++)        // the signs go first when it gets tight
            {
                float U(int k) => Weather.Unit(Weather.Mix((long)(shell.Seed >> 8) + i, 540 + k));
                var (sin, cos) = MathF.SinCos((i + 0.7f * U(0)) * MathF.Tau / plain);
                var reach = size * (1.05f + 0.55f * U(1));
                Vector3 Way(float t) => Vector3.Normalize(way + (right * cos + up * sin) * (reach * Out(0.75f * t)) - up * (size * 0.10f * t * t));
                var (now, was) = (Way(age), Way(MathF.Max(0, age - step)));
                if (now.Z < town.Low || !camera.Facing(now, 0.05f)) continue;
                var begun = Corners.Count;
                var light = Math.Clamp((1.1f + 0.6f * U(2) - age) / 0.6f, 0, 1);
                Tail(town, camera, now, Way(MathF.Max(0, age - 0.30f)), Vector3.Lerp(new(1, 0.82f, 0.50f), colour, 0.4f), 0.8f * light, 0.0017f * dot);
                Dot(town, camera, now, 32 * dot, Vector3.Lerp(colour, Vector3.One, 0.7f), light, 0.904f);
                Moved(begun, (now * town.Behind(now, 0.904f) * town.ToSky(camera.Eye, now)) - (was * town.Behind(was, 0.904f) * town.ToSky(camera.Eye, was)));
            }
        if (sign < 0) return;
        var places = SparkPlaces.Value[Math.Min(shell.Many ? 1 : 3, (int)(shell.Big * 4))][sign];
        for (var i = 0; i < places.Length; i++)
        {
            if (Corners.Count > most - 27) { NoRoom++; return; }
            var own = Weather.Unit(Weather.Mix((long)(shell.Seed >> 8) + i, 520));
            var life = 3.1f + (Burn - 3.1f) * own;
            var light = Math.Clamp((life - age) / 1.3f, 0, 1);
            if (light <= 0) continue;
            if (age > 1.6f) light *= 0.80f + 0.20f * MathF.Sin(age * (17 + 9 * own) + i * 2.4f);       // it glitters as it goes out
            Vector3 Way(float t)
            {
                var sunk = MathF.Max(0, t - 1.5f);
                var p = places[i] * (size * Out(t));
                return Vector3.Normalize(way + right * p.X + up * (p.Y - size * (0.030f + 0.035f * own) * sunk * sunk));
            }
            Vector3 On(Vector3 w, float depth) => camera.Eye + w * (depth * town.Behind(w, 1) * town.ToSky(camera.Eye, w));
            var (now, was) = (Way(age), Way(MathF.Max(0, age - step)));
            if (now.Z < town.Low || !camera.Facing(now, 0.02f)) continue;
            var by = On(now, 0.905f) - On(was, 0.905f);
            var begun = Corners.Count;
            // the tail it draws behind it: long while it shoots out, then the fine rain of a willow
            Tail(town, camera, now, Way(MathF.Max(0, age - 0.22f)), deep, 0.75f * light, 0.0015f * dot);
            var glow = Shapes[sign].Name == "Grunty" ? 0.5f : 1;                 // its eyes and nose are small, a wide glow fills them
            if (!shell.Many && (i % 2 == 0 || Corners.Count < most - 5000)) Dot(town, camera, now, 200 * glow * dot, deep, 0.66f * light, 0.905f);
            else if (i % 2 == 0 && Corners.Count < most - 3000) Dot(town, camera, now, 250 * glow * dot, deep, 0.80f * light, 0.905f);
            Dot(town, camera, now, MathF.Min(34, 33 * dot), Vector3.Lerp(colour, Vector3.One, Math.Clamp(1.2f - 0.4f * age, 0.3f, 1)), light, 0.903f);
            Moved(begun, by);
        }
    }

    // Thin, bright where the spark is and nothing at its other end
    private void Tail(Town town, Camera camera, Vector3 now, Vector3 then, Vector3 colour, float light, float wide)
    {
        if ((now - then).LengthSquared() < 1e-6f || light <= 0) return;
        var side = Vector3.Normalize(Vector3.Cross(now, now - then)) * wide;
        Vector3 On(Vector3 w) => camera.Eye + w * (town.Behind(w, 0.906f) * town.ToSky(camera.Eye, w));
        Corners.AddRange([At(On(now + side), colour, light), At(On(now - side), colour, light), At(On(then), colour, 0)]);
    }

    private void Glow(Town town, Camera camera, Vector3 way, Vector3 right, Vector3 up, float wide, Vector3 colour, float light)
    {
        const int sides = 20;
        if (light < 0.004f) return;
        Corner P(float r, int k, float a)
        {
            var (sin, cos) = MathF.SinCos(k % sides * MathF.Tau / sides);
            var to = Vector3.Normalize(way + (right * cos + up * sin) * (r * wide));
            return At(camera.Eye + to * (0.915f * town.ToSky(camera.Eye, to)), colour, a);
        }
        for (var k = 0; k < sides; k++)
        {
            Corner a = P(0.45f, k, light * 0.42f), b = P(1, k, 0), c = P(1, k + 1, 0), d = P(0.45f, k + 1, light * 0.42f);
            Corners.AddRange([P(0, 0, light), a, d, a, b, c, a, c, d]);
        }
    }
}
