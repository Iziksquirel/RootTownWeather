using System.Numerics;

namespace RootTownWeather;

/// <summary>Wind, sunbeams and fireflies: Dun Loireag has them, and Fort Ouph sees the wind and the sunbeams from above, in the clouds below it.</summary>
public sealed partial class Sky
{
    private const int IsleSides = 14, IsleRings = 5, IsleWisps = 16;
    private const int Leaves = 260, Wisps = 30, Banks = 16, WispSides = 10, Shafts = 24, Gaps = 15, FlySides = 8;
    public const int LeafCorners = Leaves * 6, WispCorners = Wisps * WispSides * 9, IsleCorners = IsleWisps * IsleSides * (3 + 6 * (IsleRings - 1)), BrokenCorners = 4 * Banks * WispSides * 9, ShaftCorners = Shafts * 36, GapCorners = Gaps * 36;
    private static readonly Vector3 Blows = Vector3.Normalize(new(0.86f, 0.51f, 0)), Across0 = new(-Blows.Y, Blows.X, 0);
    private static readonly Vector3[] LeafColours = [new(0.36f, 0.50f, 0.16f), new(0.55f, 0.58f, 0.18f), new(0.62f, 0.42f, 0.16f), new(0.48f, 0.60f, 0.24f), new(0.70f, 0.50f, 0.20f)];

    // Leaves and blades of grass, in gusts
    private void Wind(Camera camera, double time, float much, Vector3 light, int round, int room)
    {
        const float box = 1900, tall = 760;
        var t = (float)(time % 36000);
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, k));
        // the way that the wind has gone; its speed swings between 200 and 740 a second
        static double Gone(double now) => now * 470 + 270 / 0.42 * Math.Sin(now * 0.42 % (2 * Math.PI)) * 0.55 + 270 / 1.13 * Math.Sin(now * 1.13 % (2 * Math.PI)) * 0.45;
        var most = Corners.Count + room;
        Everywhere(camera, round, Leaves * 2.6f * much * (round == 2 ? 0.7f : 1), 171, box, tall, time, (now, i, b, h) =>
        {
            var (t, gone) = ((float)(now % 36000), Gone(now));
            var u = 0.75f + 0.5f * MathF.Floor(3 * U(i, 172)) / 2;            // three speeds
            return new((float)(gone * u * Blows.X % b) + 40 * MathF.Sin(t * (1.1f + u) + i), (float)(gone * u * Blows.Y % b) + 40 * MathF.Cos(t * (0.9f + u) + 2 * i), 45 * MathF.Sin(t * (0.8f + 0.7f * U(i, 173)) + 3 * i) - (float)(now * (18 + 20 * U(i, 174)) % h));
        }, (i, at, far, seen) =>
        {
            if (Corners.Count > most - 6) return;
            var grass = i % 3 == 0;
            var size = MathF.Max(grass ? 11 : 6 + 4 * U(i, 177), far * 0.0035f);
            var a = 0.95f * seen * Math.Clamp((far - 90) / 120, 0, 1);
            var colour = LeafColours[grass ? 3 : i / 3 % LeafColours.Length] * light;
            (Vector3, Vector3) Lies(float t)                              // it tumbles as it flies
            {
                var (s, c) = MathF.SinCos(t * (3 + 4 * U(i, 175)) + i);
                var (s2, c2) = MathF.SinCos(t * (2 + 3 * U(i, 176)) + 2 * i);
                var along = grass ? Vector3.Normalize(Blows + new Vector3(0, 0, 0.5f * s)) : new Vector3(c * c2, s * c2, s2);
                var wide = Vector3.Cross(along, Vector3.Normalize(new Vector3(-s * 0.4f, c * 0.4f, 1)));
                return (along * size, wide * (grass ? MathF.Max(0.9f, far * 0.0011f) : size * 0.48f));
            }
            var ((x, y), (x0, y0)) = (Lies(t), Lies(t - (float)Step));
            Corner C(Vector3 on, Vector3 was, float bright) => At(at + on, colour * bright, a) with { DX = on.X - was.X, DY = on.Y - was.Y, DZ = on.Z - was.Z };
            Four(C(-x, -x0, 1), C(y, y0, 1.15f), C(x, x0, 1), C(-y, -y0, 0.85f));
        });
    }

    // Clouds torn by the wind that race by: over the clouds below Fort Ouph, high in the sky over Dun Loireag
    private void Racing(Town town, Camera camera, double time, float much, Vector3 colour)
    {
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, k));
        var over = Weather.Over(town);
        var count = over ? IsleWisps : Wisps;
        var (high, reach) = over ? (town.CloudSea - 190, 19000f) : (5200f, 15000f);
        for (var i = 0; i < count; i++)
        {
            var x = (float)((U(i, 181) * 2 * reach + time * (1100 + 500 * U(i, 182))) % (2 * reach)) - reach;
            var lane = ((i * 7 % count + U(i, 183)) / count * 2 - 1) * reach * 0.92f;
            var middle = Blows * x + Across0 * lane + new Vector3(0, 0, high + (over ? 70 : 240) * U(i, 184));
            var soft = much * Math.Clamp((1 - MathF.Sqrt(x * x + lane * lane) / reach) * 4, 0, 1) * (over ? 0.60f + 0.35f * U(i, 185) : 0.30f + 0.25f * U(i, 185));
            var (lang, wide) = (reach * ((over ? 0.055f : 0.07f) + 0.05f * U(i, 186)), reach * (0.028f + 0.028f * U(i, 187)));
            if (soft < 0.01f || !camera.Sees(middle, lang * 1.3f)) continue;
            var from = Corners.Count;
            Cloud(middle, Blows * lang, Across0 * wide, wide * (over ? 0.12f : -0.3f), colour, colour * 0.9f, soft, i, over);
            Moved(from, Blows * (float)(Step * (1100 + 500 * U(i, 182))));
        }
    }

    // The islands of Fort Ouph where the clouds below it are: x, y and how wide. A flat cloud would be cut off straight at their walls, so it gets thin before it reaches one
    private static readonly Vector3[] Islands = [new(-2750, -15750, 2215), new(3285, -15204, 2270), new(-8269, -9635, 2573), new(7607, -9313, 2007), new(0, -7725, 2208), new(13043, -6176, 1809), new(-12000, -5423, 1837), new(-3750, -5125, 1398), new(3750, -5125, 1398),
        new(0, 0, 2675), new(-6562, 0, 2096), new(6562, 0, 2096), new(-13875, 3750, 2281), new(13281, 5272, 2185), new(-5000, 5375, 839), new(0, 6562, 2096), new(5000, 5375, 839), new(-5028, 9472, 2197), new(5027, 9472, 2197), new(-12625, 9625, 2151), new(11469, 10969, 2133), new(-3050, 16650, 1826), new(2511, 18989, 1961)];
    // The open places between them, where the sun falls in: x, y and how far it is to the next island
    private static readonly Vector3[] Openings = [new(-3600, -11200, 2300), new(9000, -5200, 2300), new(-7600, -4800, 2300), new(12000, -2200, 2300), new(-14000, -1800, 2300), new(-9200, 3600, 2300), new(8800, 3800, 2300), new(-600, 11000, 2300), new(2800, 13400, 2300),
        new(3400, -10600, 2244), new(-8800, 11400, 2039), new(-8800, 7600, 2013), new(-10200, -2000, 1965), new(9000, 7600, 1965), new(0, -12400, 1954)];
    /// <summary>Moves a corner that lies inside an island out to its wall, and tells how thick the cloud may be there: 0 at a wall, 1 from 1200 away on.</summary>
    private static float Around(ref Vector3 at)
    {
        var free = 1200f;
        foreach (var i in Islands)
        {
            var off = new Vector2(at.X - i.X, at.Y - i.Y);
            var far = MathF.Max(1, off.Length());
            if (far < i.Z + 40) { off *= (i.Z + 40) / far; at = new(i.X + off.X, i.Y + off.Y, at.Z); return 0; }
            free = MathF.Min(free, far - i.Z - 40);
        }
        return Ease(free / 1200);
    }

    // A flat soft cloud with a ragged edge
    private void Cloud(Vector3 middle, Vector3 along, Vector3 across, float thick, Vector3 colour, Vector3 edge, float soft, int kind, bool islands = false)
    {
        // around the islands it needs small pieces, so that it is thin at their walls and not only at its own corners
        var (sides, rings) = islands ? (IsleSides, IsleRings) : (WispSides, 2);
        Corner P(int row, int k)
        {
            var a = k % sides * MathF.Tau / sides;
            var (sin, cos) = MathF.SinCos(a);
            var ring = islands ? row / (float)rings : row switch { 0 => 0, 1 => 0.55f, _ => 1 };
            var bump = a * WispSides / MathF.Tau;
            var rag = ring * (1 + (islands ? 0.12f * MathF.Sin(a * 3 + kind) + 0.08f * MathF.Sin(a * 5 + 2 * kind) : 0.16f * MathF.Sin(bump * 2.7f + kind) + 0.10f * MathF.Sin(bump * 1.9f + 2 * kind)));
            var at = middle + along * (cos * rag) + across * (sin * rag) + new Vector3(0, 0, thick * (1 - ring));
            var much = islands ? Around(ref at) * Ease(1 - ring) : ring > 0.9f ? 0 : ring > 0 ? 0.85f : 1;
            return At(at, Vector3.Lerp(colour, edge, ring), soft * much);
        }
        for (var k = 0; k < sides; k++)
        {
            Corners.AddRange([P(0, 0), P(1, k), P(1, k + 1)]);
            for (var row = 1; row < rings; row++) Four(P(row, k), P(row + 1, k), P(row + 1, k + 1), P(row, k + 1));
        }
    }

    // The broken clouds that sunbeams fall through: heaps of flat clouds, darker in the middle, bright where the sun comes round
    private void Broken(Town town, Camera camera, double time, float much, Vector3 rim, Vector3 middle)
    {
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, k));
        for (var i = 0; i < Banks * 4; i++)
        {
            var bank = i / 4;
            var (s, c) = MathF.SinCos((bank + 0.5f * U(bank, 221)) * 2.39996f + (float)(time * 0.0009 % MathF.Tau));
            var far = 13500 * MathF.Sqrt((bank + 0.5f) / Banks);
            var at = new Vector3(c * far, s * far, 5600 - far * 0.13f + 160 * (i % 4)) + new Vector3(1700 * (U(i, 222) - 0.5f) * 2, 1700 * (U(i, 223) - 0.5f) * 2, 0);
            var size = 1300 + 1000 * U(i, 224);
            if (!camera.Sees(at, size * 1.6f)) continue;
            Cloud(at, new(size * 1.25f, 0, 0), new(0, size, 0), -size * 0.10f, middle, rim, much * 0.72f, i);
        }
    }

    // One beam: a strip that always shows its broad side, soft at its edges and ends
    private void Shaft(Camera camera, Vector3 top, Vector3 foot, float wide, Vector3 colour, float light)
    {
        var side = Vector3.Normalize(Vector3.Cross(foot - top, (foot + top) / 2 - camera.Eye));
        ReadOnlySpan<(float At, float Light)> rows = [(0, 0), (0.18f, 1), (0.72f, 0.75f), (1, 0)];
        for (var y = 0; y < 3; y++)
        {
            Corner C(int x, (float At, float Light) row) => At(Vector3.Lerp(top, foot, row.At) + side * (x * wide * (0.65f + 0.5f * row.At)), colour, x == 0 ? light * row.Light : 0);
            Four(C(-1, rows[y]), C(0, rows[y]), C(0, rows[y + 1]), C(-1, rows[y + 1]));
            Four(C(0, rows[y]), C(1, rows[y]), C(1, rows[y + 1]), C(0, rows[y + 1]));
        }
    }

    // Rays that fall through broken clouds onto Dun Loireag
    private void Rays(Town town, Camera camera, double time, float much, Vector3 colour)
    {
        static float U(int i, int k) => Weather.Unit(Weather.Mix(i, k));
        var (sin, cos) = MathF.SinCos(town.SunSide);
        var lean = new Vector3(cos, sin, 0) * 2600;                           // they come from the sun's side
        for (var i = 0; i < Shafts; i++)
        {
            var group = i / 3;
            var (s, c) = MathF.SinCos((group + 0.6f * U(group, 191)) * MathF.Tau / (Shafts / 3));
            var far = 4200 + 7000 * U(group, 192);
            var foot = new Vector3(c * far, s * far, -900) + new Vector3(-s, c, 0) * ((i % 3 - 1) * (620 + 300 * U(i, 193)));
            var breath = 0.55f + 0.45f * MathF.Sin((float)(time * (0.05 + 0.04 * U(i, 194)) % (2 * Math.PI)) + 9 * U(i, 195));
            Shaft(camera, foot + lean + new Vector3(0, 0, 6200), foot, 260 + 260 * U(i, 196), colour, much * 0.42f * breath);
        }
    }

    // The same from Fort Ouph: the sun falling into the clouds below, out between the islands
    private void Falls(Town town, Camera camera, float much, Vector3 beam)
    {
        var (sin, cos) = MathF.SinCos(town.SunSide);
        for (var i = 0; i < Gaps; i++)
        {
            var middle = new Vector3(Openings[i].X, Openings[i].Y, town.CloudSea - 60);
            var size = Openings[i].Z * (0.50f + 0.09f * Weather.Unit(Weather.Mix(i, 203)));
            if (camera.Sees(middle + new Vector3(0, 0, 1800), 4200)) Shaft(camera, middle + new Vector3(cos * 1900, sin * 1900, 3600), middle, size * 0.55f, beam, much * 0.32f);
        }
    }

    // Small lights that wander over the whole town, glow up and go out again. Each has a square of its own, so they are spread evenly and never come in a swarm
    private void Fireflies(Camera camera, double time, float much, Vector3 usual, float rainbow, int room)
    {
        const float cell = 540, reach = 11500;
        const int half = (int)(reach / cell);
        var t = (float)(time % 36000);
        var from = Corners.Count;
        for (var y = -half; y <= half; y++)
            for (var x = -half; x <= half; x++)
            {
                var i = (y + half) * (2 * half + 1) + x + half;
                float U(int k) => Weather.Unit(Weather.Mix(i, k));
                if (x * x + y * y > half * half || 0.8f * U(211) > much || Corners.Count - from > room - FlySides * 3 - 6) continue;
                var at = new Vector3((x + 0.12f + 0.76f * U(218)) * cell, (y + 0.12f + 0.76f * U(219)) * cell, 30 + 900 * U(220) * (0.35f + 0.65f * U(221)))
                    + Flown(t);
                Vector3 Flown(float t) => new(110 * MathF.Sin(t * (0.13f + 0.14f * U(212)) + i) + 24 * MathF.Sin(t * 0.9f + 3 * i), 110 * MathF.Cos(t * (0.11f + 0.14f * U(213)) + 2 * i) + 24 * MathF.Cos(t * 0.7f + i), 45 * MathF.Sin(t * (0.3f + 0.3f * U(214)) + i));
                var off = at - camera.Eye;
                var far = Vector3.Dot(off, camera.Ahead);
                if (far < 80 || MathF.Abs(Vector3.Dot(off, camera.Right)) > far * camera.Wide * 1.1f + 60 || MathF.Abs(Vector3.Dot(off, camera.Up)) > far * camera.High * 1.1f + 60) continue;
                var glow = MathF.Pow(MathF.Max(0, 0.5f + 0.5f * MathF.Sin(t * (0.5f + 0.7f * U(215)) + 7 * U(216))), 1.3f) * Math.Clamp((far - 80) / 100, 0, 1);
                // the further off, the fewer are seen, or they would run together at the horizon
                var seen = 2300 + 10000 * U(222) * U(222) * U(222);
                glow *= Math.Clamp((much - 0.8f * U(211)) * 5, 0, 1) * Math.Clamp((seen - far) / 900 + 1, 0, 1) * (1 - 0.35f * Math.Clamp(far / 11000, 0, 1));
                if (glow < 0.02f) continue;
                // with all the colours each has its own, and goes slowly on from it
                var colour = rainbow > 0 ? Vector3.Lerp(usual, Hue(U(223) + t * (0.012f + 0.02f * U(224))), rainbow) : usual;
                var (big, core) = (MathF.Max(20 + 10 * U(217), far * 0.0125f), MathF.Max(2.4f, far * 0.0023f));
                var (sides, first) = (far > 2600 ? 5 : FlySides, Corners.Count);
                Corner G(int k) { var (s, c) = MathF.SinCos(k * MathF.Tau / sides); return At(at + camera.Right * (c * big) + camera.Up * (s * big), colour, 0); }
                var middle = At(at, colour, glow * 0.52f);
                for (var k = 0; k < sides; k++) Corners.AddRange([middle, G(k), G(k + 1)]);
                var (r, u, hot) = (camera.Right * core, camera.Up * core, Vector3.Lerp(colour, Vector3.One, 0.65f));
                Four(At(at - r, hot, glow), At(at + u, hot, glow), At(at + r, hot, glow), At(at - u, hot, glow));
                Moved(first, Flown(t) - Flown(t - (float)Step));
            }
    }

    // A bright colour of the rainbow, 0 to 1 once round
    private static Vector3 Hue(float at)
    {
        static float Of(float x) => 0.22f + 0.78f * Math.Clamp(MathF.Abs((x - MathF.Floor(x)) * 6 - 3) - 1, 0, 1);
        return new(Of(at), Of(at + 2 / 3f), Of(at + 1 / 3f));
    }
}
