using System.Numerics;

namespace RootTownWeather;

// Clouds over Carmina: torn puffs that drift slowly past the moon and the stars. Now and then something flickers inside them, without a sound.
public sealed partial class Sky
{
    // Rows from the horizon to the top. Higher up the columns come closer together, so there every second one is left out, and near the top three of four
    private const int CloudAcross = 168, CloudUp = 33, CloudHalf = 19, CloudQuarter = 26, CloudMap = 256;
    /// <summary>In one of ten such stretches the clouds flicker once, so about every five minutes while there are any.</summary>
    public const double FlickerStretch = 30;
    private readonly (Vector3 Way, Vector3 Colour, float Alpha)[] _cloud = new (Vector3, Vector3, float)[CloudAcross * (CloudUp + 1)];

    /// <summary>The flicker right now: how bright (0 = none), and where in the sky.</summary>
    public static (float Light, Vector3 Way) Flicker(Town town, double time)
    {
        var stretch = (long)Math.Floor(time / FlickerStretch);
        if (Weather.Mix(stretch, 131) % 10 != 0) return (0, Vector3.UnitZ);
        float U(int k) => Weather.Unit(Weather.Mix(stretch, 132 + k));
        var since = (float)(time - stretch * FlickerStretch - 2 - 24 * U(0));
        // two or three weak pulses that run into each other
        var light = 0f;
        for (var i = 0; i < 3; i++)
        {
            var t = since - i * (0.22f + 0.16f * U(1 + i));
            if (t > 0) light += (i == 1 ? 1 : 0.55f) * MathF.Min(1, t / 0.05f) * MathF.Exp(-t / (0.10f + 0.10f * U(4 + i)));
        }
        if (since > 3 || light < 0.003f) return (0, Vector3.UnitZ);
        // where the clouds are thickest of some places, mostly over the sides that the houses leave open
        var (best, most) = (Vector3.UnitZ, float.MinValue);
        for (var i = 0; i < 8; i++)
        {
            var side = i < 6 ? town.Open[i % town.Open.Length].Middle + 1.1f * (U(10 + 2 * i) - 0.5f) : U(10 + 2 * i) * MathF.Tau;
            var way = Direction(side, 0.32f + 0.45f * U(11 + 2 * i));
            var thick = Thick(way, stretch * FlickerStretch + 15).First + 0.12f * U(30 + i);
            if (thick > most) (best, most) = (way, thick);
        }
        return (MathF.Min(1, light), best);
    }

    // Like the clouds of the grasslands at night: two layers of the same torn puffs that drift over each other at different speeds. The game has a picture for them; this one is worked out,
    // once: 256 x 256, and its sides fit together
    private static readonly float[] CloudPuffs = MakePuffs();
    private static float[] MakePuffs()
    {
        static float Dot(int x, int y, int cells, int salt) => Weather.Unit(Weather.Mix((x % cells) * 4099L + y % cells, 700 + salt));
        static float Layer(float u, float v, int cells, int salt)
        {
            var (x, y) = (u * cells, v * cells); var (i, j) = ((int)x, (int)y); var (a, b) = (Ease(x - i), Ease(y - j));
            return float.Lerp(float.Lerp(Dot(i, j, cells, salt), Dot(i + 1, j, cells, salt), a), float.Lerp(Dot(i, j + 1, cells, salt), Dot(i + 1, j + 1, cells, salt), a), b);
        }
        var map = new float[CloudMap * CloudMap];
        for (var y = 0; y < CloudMap; y++)
            for (var x = 0; x < CloudMap; x++)
            {
                var (u, v) = (x / (float)CloudMap, y / (float)CloudMap);
                float sum = 0, much = 1;
                for (var (o, cells) = (0, 5); o < 5; o++, cells *= 2, much *= 0.56f) sum += much * (Layer(u, v, cells, o) - 0.5f);
                map[y * CloudMap + x] = Math.Clamp((sum + 0.05f) / 0.52f, 0, 1);
            }
        return map;
    }

    private static float Puff(float u, float v)
    {
        u = (u - MathF.Floor(u)) * CloudMap; v = (v - MathF.Floor(v)) * CloudMap;
        var (i, j) = ((int)u, (int)v); var (a, b) = (u - i, v - j);
        float P(int x, int y) => CloudPuffs[(y & CloudMap - 1) * CloudMap + (x & CloudMap - 1)];
        return float.Lerp(float.Lerp(P(i, j), P(i + 1, j), a), float.Lerp(P(i, j + 1), P(i + 1, j + 1), a), b);
    }

    // How thick the two layers are in a direction. They lie on a flat dome, as in the grasslands: so the clouds get smaller towards the horizon, but not without end
    private static (float First, float Second) Thick(Vector3 way, double time)
    {
        const float wide = 33000, high = 12000, foot = -3000;
        var flat = way.X * way.X + way.Y * way.Y; var (a, b, c) = (flat / (wide * wide) + way.Z * way.Z / (high * high), -way.Z * foot / (high * high), foot * foot / (high * high) - 1);
        var far = (-b + MathF.Sqrt(b * b - a * c)) / a; var (x, y) = (way.X * far, way.Y * far);
        float Slow(double each) => (float)(time / each % 1);
        return (Puff(x / 27000 + Slow(2400), y / 27000 + Slow(5200)), Puff(x / 41000 + 0.37f - Slow(9000), y / 41000 + 0.61f + Slow(4100)));
    }

    private void NightClouds(Town town, Camera camera, double time, float much, Vector3 moon, float moonlight)
    {
        var (flash, from) = Flicker(town, time);
        flash *= FlashMuch;
        static float Up(int y) => -0.02f + (MathF.PI / 2 + 0.02f) * (0.8f * y / CloudUp + 0.2f * y * y / (CloudUp * CloudUp));
        static int Step(int y) => y >= CloudQuarter ? 4 : y >= CloudHalf ? 2 : 1;                // of the columns between row y and y + 1
        Span<bool> need = stackalloc bool[CloudAcross];
        for (var y = 0; y <= CloudUp; y++)
        {
            // only what is in sight, and a little around it
            need.Clear(); var (up, step) = (Up(y), Step(Math.Min(y, CloudUp - 1)));
            for (var x = 0; x < CloudAcross; x += step) if (camera.Facing(town.Pin(camera.Eye, Direction(x * MathF.Tau / CloudAcross, up)), 0.16f)) need[x] = true;
            for (var x = 0; x < CloudAcross; x++)
            {
                ref var p = ref _cloud[y * CloudAcross + x]; p = default;
                if (x % step == 0 && need[x]) p = Cloud(x, up);
            }
            // where the columns get fewer, the ones between must lie exactly on the line that the next row draws, or a gap shows
            if (y > 0 && Step(y - 1) is var fine && fine < step)
                for (var x = fine; x < CloudAcross; x += step)
                {
                    var (l, r) = (_cloud[y * CloudAcross + x - fine], _cloud[y * CloudAcross + (x + fine) % CloudAcross]);
                    if (l.Way != default && r.Way != default) _cloud[y * CloudAcross + x] = ((l.Way + r.Way) / 2, (l.Colour + r.Colour) / 2, (l.Alpha + r.Alpha) / 2);
                }
        }
        (Vector3, Vector3, float) Cloud(int x, float up)
        {
            var way = Direction(x * MathF.Tau / CloudAcross, up);
            var (first, second) = Thick(way, time);
            // the colours of the grasslands' two layers: blue grey, the thick parts a little lighter
            var alpha = 1 - (1 - 0.80f * first) * (1 - 0.52f * second);
            var d = MathF.Min(1, first + 0.6f * second);
            var colour = Vector3.Lerp(new(0.165f, 0.180f, 0.265f), new(0.265f, 0.280f, 0.370f), d);
            var low = MathF.Exp(-MathF.Max(0, way.Z) * 5);
            colour += new Vector3(0.050f, 0.036f, 0.020f) * low;                                    // only a breath of the city's light
            if (moonlight > 0.01f)
            {
                var near = MathF.Max(0, (Vector3.Dot(way, moon) - 0.84f) / 0.16f);
                colour += new Vector3(0.36f, 0.40f, 0.48f) * (moonlight * near * near * (1 - 0.55f * d));     // brighter before the moon
            }
            var glow = 0f;
            if (flash > 0.003f)
            {
                var near = MathF.Exp(-(1 - Vector3.Dot(way, from)) * 13);
                colour += new Vector3(0.70f, 0.76f, 1.05f) * (flash * near * (0.35f + 0.65f * d));
                glow = 0.12f * flash * near;
            }
            var top = MathF.Max(colour.X, MathF.Max(colour.Y, colour.Z)); if (top > 0.90f) colour *= 0.90f / top;     // the same colour, never burnt out
            return (way, colour, much * MathF.Min(0.92f, alpha + glow) * Math.Clamp((up + 0.02f) / 0.10f, 0, 1));
        }
        for (var y = 0; y < CloudUp; y++)
        {
            var step = Step(y);
            for (var x = 0; x < CloudAcross; x += step)
            {
                var (a, b, c, d) = (_cloud[y * CloudAcross + x], _cloud[y * CloudAcross + (x + step) % CloudAcross], _cloud[(y + 1) * CloudAcross + (x + step) % CloudAcross], _cloud[(y + 1) * CloudAcross + x]);
                if (a.Way == default || b.Way == default || c.Way == default || d.Way == default || MathF.Max(MathF.Max(a.Alpha, b.Alpha), MathF.Max(c.Alpha, d.Alpha)) < 0.012f) continue;
                if (!camera.Facing(town.Pin(camera.Eye, Vector3.Normalize(a.Way + c.Way)), 0.05f)) continue;
                Corner C((Vector3 Way, Vector3 Colour, float Alpha) p) => OnSky(town, camera, p.Way, p.Colour, p.Alpha, town.Behind(p.Way, 0.915f));
                if (MathF.Abs(a.Alpha - c.Alpha) < MathF.Abs(b.Alpha - d.Alpha)) Four(C(a), C(b), C(c), C(d));     // along the edge of a cloud, not across it
                else Four(C(b), C(c), C(d), C(a));
            }
        }
    }
}
