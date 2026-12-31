using System.Numerics;

namespace RootTownWeather;

/// <summary>Net Slum, the hidden root town where deleted data and stray AIs gather. Always night, a heap of houses that floats in an empty sky; its weather is made of broken data..</summary>
public static class Slum
{
    // The sky is a tilted ball around the middle, about 19,000 wide and 11,000 high, above and below the town alike. The town: x -5,100 to 4,500, y -6,700 to 6,600, houses up to 1,446
    public static readonly Town Town = new(6, "Net Slum", new(0, 0), 17500, 9600, 0, -0.9f, new(0.034f, 0.040f, 0.066f), 260, 5200, 2600,
        [(-1.2f, 1.2f), (1.9f, 1.2f)])
    {
        Fires = 1.75f /* over the town, seen from the gate */, Gate = new(600, -4200, 0), Slum = true,
        // of 20 turns; the rare ones have one in ten each, and so has the Mad Grass
        Turns = [(Look.Clear, 3), (Look.CodeRain, 3), (Look.DeletedData, 2), (Look.Fog, 2), (Look.Storm, 2), (Look.MadGrass, 2), (Look.SquareFireworks, 2), (Look.BorrowedSky, 2), (Look.Unfinished, 2)],
        // the shops in the colours that lie on the ground around them, then the lamps
        FogLights = [new(new(1350, 3000, 260), new(1, 0.62f, 0.30f), 950, default), new(new(-1800, 5000, 260), new(1, 0.36f, 0.86f), 950, default), new(new(-3450, 3000, 260), new(0.42f, 1, 0.52f), 950, default), new(new(-1200, 2070, 320), new(1, 0.88f, 0.34f), 1050, default),
            new(new(900, -2200, 260), new(0.62f, 0.82f, 1), 900, default), new(new(-300, 80, 260), new(0.36f, 1, 0.92f), 900, default),
            .. new Vector3[] { new(1875, -4500, 450), new(600, -4975, 450), new(-425, -4200, 450), new(-725, -2700, 450), new(-1675, -1500, 450), new(-2225, 0, 450), new(-2825, 1500, 450), new(-3125, 3900, 450), new(-900, 4625, 450), new(675, 1200, 450), new(1200, -1625, 450) }.Select(l => new FogLight(l, new(0.78f, 0.92f, 1), 520, default))],
    };

    // --- the storm ---
    private const double Every = 6.7;
    /// <summary>The bolt of this moment: how bright, how many seconds it has been, and a number to tell it from others.</summary>
    public static (float Light, float Age, ulong Seed) Bolt(double time)
    {
        var count = (long)Math.Floor(time / Every);
        float U(int k) => Weather.Unit(Weather.Mix(count, 710 + k));
        if (U(0) < 0.2f) return default;
        var t = (float)(time - count * Every - U(1) * (Every - 1.4));
        if (t is < 0 or > 1.2f) return default;
        // on and off like a bad cable, not as real lightning does
        var on = t < 0.10f || t is > 0.17f and < 0.30f || t > 0.38f && U(2) > 0.4f;
        return (on ? MathF.Exp(-t * 2.6f) : 0.06f, t, Weather.Mix(count, 719));
    }
    /// <summary>Where a bolt comes down: around the town, never into it.</summary>
    public static Vector3 Struck(ulong seed) { var (s, c) = MathF.SinCos(Weather.Unit(Weather.Mix((long)(seed >> 1), 1)) * MathF.Tau); var r = 1 + 0.35f * Weather.Unit(Weather.Mix((long)(seed >> 1), 2)); return new(c * 6200 * r, s * 8000 * r, 0); }
    /// <summary>The same for the thunder.</summary>
    public static IEnumerable<(double At, float Far, ulong Seed, Vector3 Place)> Strikes(double from, double to)
    {
        for (var count = (long)Math.Floor(from / Every); count * Every <= to; count++)
        {
            if (Weather.Unit(Weather.Mix(count, 710)) < 0.2f) continue;
            var at = count * Every + Weather.Unit(Weather.Mix(count, 711)) * (Every - 1.4);
            var seed = Weather.Mix(count, 719);
            if (at >= from && at < to) yield return (at, 0.35f, seed, Struck(seed) + new Vector3(0, 0, 2500));
        }
    }

    // --- Helba's fireworks ---
    private const double Shot = 0.72;
    public static IEnumerable<Shell> Shells(Air air, double from, double to)
    {
        for (var n = (long)Math.Floor(from / Shot); n * Shot < to; n++)
        {
            float U(int k) => Weather.Unit(Weather.Mix(n, 730 + k));
            var bursts = (n + 0.8 * U(0)) * Shot;
            // in waves: many, then only a few
            if (bursts < from || bursts >= to || U(1) > 0.62 + 0.38 * Math.Sin(bursts / 23 % Math.Tau)) continue;
            var (s, c) = MathF.SinCos(U(2) * MathF.Tau);
            var (high, flat) = MathF.SinCos(0.42f + 0.42f * U(3));
            yield return new(bursts, new(c * flat, s * flat, high), (int)(U(4) * 3), U(5) * U(5), Weather.Mix(n, 739));
        }
    }

    // --- the Mad Grass: one floats by overhead, some seconds later two, minutes later three, minutes later ten at once, and as the weather ends a small one that chases the pack ---
    /// <summary>When a sky was picked in the settings.</summary>
    public static double Picked;
    /// <summary>How long this weather lasts, in seconds since its turn began, and how long until it starts over when it was picked in the settings.</summary>
    public const double GrassLasts = 600;
    public const double GrassAgain = 660;
    public readonly record struct Floating(double From, float Across, float Behind, float High, float Size, float Speed, int Kind);
    public static readonly Floating[] Pack = Flock();
    /// <summary>Each comes this far from the middle, and leaves as far beyond it.</summary>
    public const float GrassReach = 9200;
    private static Floating[] Flock()
    {
        var all = new List<Floating> { new(55, -150, 0, 1880, 2.5f, 270, 0), new(68, -520, 0, 1960, 2.4f, 270, 1), new(68, 330, 420, 1820, 2.5f, 270, 2), new(300, 0, 0, 1850, 2.6f, 270, 3), new(300, -780, 520, 2010, 2.4f, 270, 4), new(300, 640, 700, 1900, 2.5f, 270, 5) };
        ReadOnlySpan<(float A, float B)> places = [(0, 0), (-620, 380), (560, 470), (-1180, 900), (1150, 980), (-60, 1010), (-640, 1500), (520, 1580), (-1240, 2030), (30, 2120)];
        for (var i = 0; i < places.Length; i++) all.Add(new(540, places[i].A, places[i].B, 1830 + 90 * (i * 7 % 5), 2.3f + 0.1f * (i * 3 % 5), 270, 6 + i));
        all.Add(new(GrassLasts - 24, 90, 0, 1700, 1.15f, 400, 40));
        return [.. all];
    }
    /// <summary>The way they float: over the gate, then over the open place in the middle.</summary>
    public static readonly Vector3 Along = Vector3.Normalize(new(-0.25f, 0.97f, 0)), Side = new(Along.Y, -Along.X, 0);
    /// <summary>Where one of them is, so many seconds after the weather began, and how it lies: its own x, y (from the roots to the flower) and z.</summary>
    public static (Vector3 At, Vector3 X, Vector3 Y, Vector3 Z, float Part) Place(Floating f, double since)
    {
        var t = (float)(since - f.From);
        var on = t * f.Speed - f.Behind;
        float W(float speed, int k) => MathF.Sin(t * speed + f.Kind * 1.7f + k * 2.1f);
        var hurry = f.Size < 2 ? 1.9f : 1;                                 // the small one paddles
        var at = Along * (on - GrassReach) + Side * (f.Across + 110 * W(0.33f, 0) + 40 * W(0.81f, 1)) + new Vector3(-350, 0, f.High + 70 * W(0.52f * hurry, 2) + 26 * W(1.3f * hurry, 3));
        at += Along * (60 * W(0.4f, 4));
        // the flower goes ahead and a little up; it rocks and slowly rolls
        var (lean, roll, yaw) = (0.32f + 0.26f * W(0.47f * hurry, 5) + 0.07f * W(1.7f * hurry, 6), 0.75f * W(0.29f * hurry, 7) + 0.18f * W(1.1f * hurry, 8), 0.38f * W(0.23f * hurry, 9));
        var ahead = Along * MathF.Cos(yaw) + Side * MathF.Sin(yaw);
        var y = ahead * MathF.Cos(lean) + Vector3.UnitZ * MathF.Sin(lean);
        var x = Vector3.Normalize(Vector3.Cross(y, Vector3.UnitZ));
        var z = Vector3.Cross(x, y);                                       // its face looks down at the streets
        z = -z; x = -x;
        var (s, c) = MathF.SinCos(roll);
        return (at, x * c + z * s, y, z * c - x * s, on / (2 * GrassReach));
    }
}

public sealed partial class Sky
{
    private static float V(long a, long b) => Weather.Unit(Weather.Mix(a, b));
    private static int Tick(double time, double each) => (int)((long)Math.Floor(time / each) % 100000000);

    private void SlumSky(Town town, Camera camera, double time, Air air)
    {
        var (clear, rain, data, mist, storm) = (air.Much(Look.Clear), air.Much(Look.CodeRain), air.Much(Look.DeletedData), air.Much(Look.Fog), air.Much(Look.Storm));
        var (works, borrowed, bare, grass) = (air.Much(Look.SquareFireworks), air.Much(Look.BorrowedSky), air.Much(Look.Unfinished), air.Much(Look.MadGrass));
        var show = air.Now == Look.Fireworks || air.Was == Look.Fireworks;       // the New Year's
        var bolt = storm > 0.01f ? Slum.Bolt(time) : default;
        var flash = storm * bolt.Light * FlashMuch;

        // --- the sky ---
        var tint = new Vector3(0.010f, 0.055f, 0.050f) * rain + new Vector3(0.095f, 0.030f, 0.170f) * storm + new Vector3(0.018f, 0.020f, 0.050f) * (data + works) + new Vector3(0.040f, 0.046f, 0.074f) * mist;
        var thick = 0.52f * rain + 0.50f * storm + 0.30f * (data + works) + 0.90f * mist;
        if (thick > 0.01f) SlumDome(town, camera, tint / MathF.Max(0.01f, rain + storm + data + works + mist) + new Vector3(0.42f, 0.34f, 0.62f) * flash, thick);
        var stars = clear + 0.65f * grass + 0.45f * works + 0.35f * borrowed;
        if (stars > 0.02f) SquareStars(town, camera, time, MathF.Min(1, stars), clear);
        if (borrowed > 0.005f) Borrowed(town, camera, time, borrowed);
        if (bare > 0.005f) Unfinished(town, camera, time, bare);
        if (storm > 0.01f) { Torn(town, camera, time, storm); if (flash > 0.01f) SquareBolt(camera, bolt.Seed, flash, bolt.Age); }
        if (works > 0.01f) SquareWorks(camera, time, Slum.Shells(air, time - SquareBurn, time + SquareRise), works);
        if (show) SquareWorks(camera, time, Shells(town, air, time - SquareBurn, time + SquareRise), 1);

        // --- the air ---
        if (mist > 0.003f)
        {
            Fog(camera, time, mist, town.FogColour, town.FogFrom, town.FogTo, town.FogTop, camera.Eye.Z - 200, 0.7f, 14, thin: 1.25f);
            foreach (var light in town.FogLights.OrderByDescending(s => Vector3.DistanceSquared(s.At, camera.Eye)))
            {
                var way = light.At - camera.Eye;
                var far = way.Length();
                if (far < 60 || !camera.Facing(way / far, 0.08f + light.Size / far)) continue;
                // now and then one flickers
                var on = V(Tick(time, 0.09), (long)light.At.X) < 0.86f || V(Tick(time, 2.3), (long)light.At.Y) < 0.75f ? 1 : 0.35f;
                Glow(camera, light, 0.95f * mist * on * MathF.Max(0.34f, MathF.Exp(-MathF.Max(0, far - 900) / 4600)), way, far, 1);
            }
            Grains(camera, time, mist);
        }
        GateLight(town, camera, time, 1, mist);
        if (rain > 0.01f) CodeRain(camera, time, rain);
        if (data > 0.01f) Deleted(camera, time, data);
        if (grass > 0.01f) for (var round = 2; round >= 0; round--) Wind(camera, time, 0.22f * grass, new(0.62f, 0.66f, 0.70f), round, 700);
        if (air.Now == Look.MadGrass || air.Was == Look.MadGrass) MadGrass(camera, time - air.Began);
        _lights = Math.Max(0, Corners.Count - GameSkyMost);
    }

    // A square that faces the camera and stands upright
    private void Square(Camera camera, Vector3 at, float half, Vector3 colour, float light)
    {
        var (r, u) = (camera.Right * half, camera.Up * half);
        Four(At(at - r - u, colour, light), At(at + r - u, colour, light), At(at + r + u, colour, light), At(at - r + u, colour, light));
    }

    private void SlumDome(Town town, Camera camera, Vector3 colour, float much)
    {
        const int across = 20;
        ReadOnlySpan<float> ups = [-MathF.PI / 2, -0.9f, -0.35f, 0, 0.35f, 0.9f, MathF.PI / 2];
        var up = ups.ToArray();
        Corner C(int x, int y) => OnSky(town, camera, Direction(x % across * MathF.Tau / across, up[y]), colour, much, 0.985f);
        for (var y = 0; y < up.Length - 1; y++) for (var x = 0; x < across; x++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
    }

    // --- clear void: the stars are pixels. Some blink out, and some die: red, green, blue, gone, and after a while there again ---
    private void SquareStars(Town town, Camera camera, double time, float light, float dying)
    {
        for (var i = 0; i < 1500; i++)
        {
            var s = AllStars[i];
            var bright = Math.Clamp(light * 1.6f - s.Start, 0, 1) * s.Light * (i < 260 ? 1 : 0.8f);
            if (bright <= 0) continue;
            var way = town.Pin(camera.Eye, s.Way);
            if (!camera.Facing(way)) continue;
            var (colour, kind) = (s.Colour, V(i, 700));
            if (kind < 0.16f && V(Tick(time + i * 0.37, 0.16 + 0.3 * V(i, 701)), 702 + i) < 0.35f) continue;
            if (kind > 0.90f && dying > 0.5f)
            {
                var age = (float)((time / (14 + 20 * V(i, 703)) + V(i, 704)) % 1) * (14 + 20 * V(i, 703));
                if (age is > 1.2f and < 6) continue;
                if (age < 1.2f) { bright = 1; colour = ((int)(age * 7) % 4) switch { 0 => new(1, 0.15f, 0.20f), 1 => new(0.15f, 1, 0.35f), 2 => new(0.25f, 0.40f, 1), _ => Vector3.One }; }
            }
            var far = 0.94f * town.ToSky(camera.Eye, way);
            var half = far * (i < 260 ? 0.0017f + 0.0014f * V(i, 705) : 0.0012f);
            var (right, up) = Frame(way);
            var at = camera.Eye + way * far;
            Corner C(float x, float y) => At(at + (right * x + up * y) * half, colour, bright);
            Four(C(-1, -1), C(1, -1), C(1, 1), C(-1, 1));
        }
    }

    // --- code rain: strings of signs that light up from top to bottom, as if they fell. Each sign keeps its place, so nothing has to glide ---
    private static readonly (int X, int Y, int Wide)[][] Signs = [.. Enumerable.Range(0, 48).Select(g =>
    {
        var runs = new List<(int, int, int)>();
        for (var y = 0; y < 5; y++)
        {
            Span<bool> on = stackalloc bool[5];
            for (var x = 0; x < 3; x++) { var lit = V(g * 100 + y * 5 + x, 720) < (y == 2 ? 0.75f : 0.55f); on[x] = lit; if (g % 2 == 0) on[4 - x] = lit; else on[x + 1] |= lit && x == 2; }
            for (var x = 0; x < 5; x++) if (on[x]) { var from = x; while (x < 5 && on[x]) x++; runs.Add((from, y, x - from)); }
        }
        return runs.ToArray();
    })];
    private readonly List<(float Far, int I, Vector3 At)> _columns = [];
    private void CodeRain(Camera camera, double time, float much)
    {
        const float gap = 262, cell = 56, dot = 8.5f, top = 3300;
        // one string to each field of a net that lies over the town and the emptiness around it
        _columns.Clear();
        for (var gx = -32; gx <= 32; gx++)
            for (var gy = -38; gy <= 38; gy++)
            {
                var i = (gx + 100) * 1000 + gy + 100;
                var at = new Vector3((gx + 0.9f * V(i, 721)) * gap, (gy + 0.9f * V(i, 722)) * gap, 0);
                var off = at - camera.Eye;
                off.Z = 0;
                var far = off.Length();
                if (far < 150 || far > 8200 || far > 3200 && i % 2 == 0 || far > 5200 && i % 3 == 0 || V(i, 723) >= much * FallMuch || Vector3.Dot(off, camera.Right) is var x && MathF.Abs(x) > (Vector3.Dot(off, camera.Ahead) + 1400 * MathF.Abs(camera.Ahead.Z)) * camera.Wide * 1.2f + 200) continue;
                _columns.Add((far, i, at));
            }
        _columns.Sort((a, b) => a.Far.CompareTo(b.Far));
        (bool Town, int Rows, int Lang, float Speed, int Head) Runs(int i, Vector3 foot)
        {
            var town = MathF.Abs(foot.X + 300) < 4700 && MathF.Abs(foot.Y) < 6400;
            var (low, lang, speed) = (town ? 0f : -3400f, 11 + (int)(12 * V(i, 724)), 9 + 11 * V(i, 725));      // signs a second
            var rows = (int)((top - low) / cell);
            var whole = rows + lang + 6;
            var run = time * speed / whole + V(i, 726);
            return (town, rows, lang, speed, (int)((run - Math.Floor(run)) * whole));
        }
        // the nearest first, until there is no more room; what is out of the picture takes none
        var (room, many) = (Math.Min(LiaRoom, 19000), 0);
        for (; many < _columns.Count; many++)
        {
            var (far, i, foot) = _columns[many];
            var (_, rows, lang, _, head) = Runs(i, foot);
            for (var row = Math.Max(0, head - lang + 1); row <= head && row < rows; row++) if (camera.Sees(foot + new Vector3(0, 0, top - (row + 1) * cell), 80)) room -= far < 1100 ? 50 : far < 2600 ? 12 : 4;
            if (room < 400) break;
        }
        for (var k = many - 1; k >= 0; k--)
        {
            var (far, i, foot) = _columns[k];
            var (town, rows, lang, speed, head) = Runs(i, foot);
            var side = Vector3.Normalize(new Vector3(camera.Right.X, camera.Right.Y, 0));
            var dim = 1 - 0.55f * Math.Clamp((far - 1500) / 6500, 0, 1);
            for (var b = 0; b < lang; b++)
            {
                var row = head - b;
                if (row < 0 || row >= rows) continue;
                var at = foot + new Vector3(0, 0, top - (row + 1) * cell);
                if (!camera.Sees(at, 80)) continue;
                var fade = 1 - (float)b / lang;
                var (colour, light) = b == 0 ? (new Vector3(0.82f, 1, 0.92f), 0.98f) : (new Vector3(0.12f, 0.55f + 0.38f * fade, 0.46f), 0.85f * fade * dim);
                // a sign changes now and then; a broken one is missing, or pink
                var odd = V(i * 97L + row, 727 + Tick(time + V(row, i), 0.7 + V(i, 728)));
                if (odd < 0.05f) continue;
                if (odd > 0.985f) colour = new(1, 0.25f, 0.62f);
                Corner C(float x, float y) => At(at + side * ((x - 2.5f) * dot) + new Vector3(0, 0, y * dot), colour, light);
                if (far < 1100) foreach (var (x, y, wide) in Signs[(int)(odd * 4800) % 48]) Four(C(x, y), C(x + wide - 0.12f, y), C(x + wide - 0.12f, y + 0.88f), C(x, y + 0.88f));
                else if (far < 2600) { var m = (int)(odd * 1000) % 3; Four(C(0, 0), C(m == 0 ? 2 : 5, 0), C(m == 0 ? 2 : 5, 2), C(0, 2)); Four(C(m == 1 ? 0 : 2, 2.7f), C(5, 2.7f), C(5, 4.8f), C(m == 1 ? 0 : 2, 4.8f)); }
                else if (b % 2 == 0) Four(C(0.4f, -2), C(4.4f, -2), C(4.4f, 4.6f), C(0.4f, 4.6f));
            }
            // it breaks up where it meets the street
            var since = (head - rows) / speed;
            if (!town || since is < 0 or > 0.9f || far > 2600) continue;
            for (var p = 0; p < 7; p++)
            {
                var (s, c) = MathF.SinCos(V(i, 740 + p) * MathF.Tau);
                var fly = 150 + 170 * V(i, 750 + p);
                var at = foot + new Vector3(c * fly * since, s * fly * since, MathF.Max(6, 12 + (260 * V(i, 760 + p) + 90) * since - 480 * since * since));
                Square(camera, at, MathF.Max(5 + 4 * V(i, 770 + p), far * 0.0016f), p % 3 == 0 ? new(0.8f, 1, 0.92f) : new(0.16f, 0.9f, 0.55f), 0.9f * (1 - since / 0.95f));
            }
        }
    }

    // --- deleted data: bits of erased things float up into the void. Only a few at a time ---
    private void Deleted(Camera camera, double time, float much)
    {
        const float low = -700, high = 4300;
        for (var i = 0; i < 820; i++)
        {
            if (V(i, 780) > much) continue;
            var speed = 34 + 52 * V(i, 781);
            double Up(double now) => (now * speed / (high - low) + V(i, 782)) % 1;
            Vector3 On(double now) { var t = (float)(now % 36000); return new(-300 + 13500 * (V(i, 783) - 0.5f) + 46 * MathF.Sin(t * 0.21f + i), 17000 * (V(i, 784) - 0.5f) + 46 * MathF.Cos(t * 0.17f + 2 * i), low + (high - low) * (float)Up(now)); }
            var (at, part) = (On(time), (float)Up(time));
            var far = Vector3.Dot(at - camera.Eye, camera.Ahead);
            if (far < 170 || !camera.Sees(at, 90)) continue;
            // it gets smaller until nothing is left of it
            var gone = MathF.Min(1, part * 10) * MathF.Min(1, (1 - part) * 2.2f);
            var half = (8 + 17 * V(i, 785) * V(i, 785)) * (0.35f + 0.65f * gone);
            var colour = V(i, 786) switch { < 0.50f => new(0.80f, 0.86f, 0.90f), < 0.86f => new(0.46f, 0.54f, 0.62f), < 0.94f => new(0.24f, 0.82f, 0.78f), _ => new Vector3(0.92f, 0.34f, 0.62f) };
            var light = 0.72f * gone * Math.Clamp((far - 170) / 250, 0, 1) * (V(Tick(time + V(i, 787), 0.13), 788 + i) < 0.06f ? 0.15f : 1);
            var from = Corners.Count;
            Square(camera, at, MathF.Max(half, far * 0.0014f), colour, light);
            if (i % 9 == 0)                                               // a bigger piece that sheds small ones
                for (var k = 0; k < 4; k++) { var drop = (float)((time * 0.22 + k * 0.25) % 1); Square(camera, at + camera.Right * (half * (2.1f * (k % 2) - 1.05f) * (1 + drop)) + new Vector3(0, 0, -half * (1.6f + 5 * drop)), MathF.Max(half * 0.42f, far * 0.0009f), colour, light * (1 - drop)); }
            var by = On(time) - On(time - Step);
            if (by.Z >= 0) Moved(from, by);
        }
    }

    // --- static fog: grains that jump about, and now and then a band of them rolls through the picture ---
    private void Grains(Camera camera, double time, float much)
    {
        var tick = Tick(time, 0.075);
        var roll = (float)(time / 5.3 % 1) * 2.6f - 1.3f;
        for (var i = 0; i < 620; i++)
        {
            float U(int k) => Weather.Unit(Weather.Mix(tick * 700L + i, 790 + k));
            var band = i % 4 == 0;
            var (x, y) = (2.1f * U(0) - 1.05f, band ? roll + 0.16f * (U(1) - 0.5f) : 2.1f * U(1) - 1.05f);
            if (MathF.Abs(y) > 1.05f) continue;
            var far = 330 + 4200 * U(2) * U(2);
            var at = camera.Eye + (camera.Ahead + camera.Right * (x * camera.Wide) + camera.Up * (y * camera.High)) * far;
            var (r, u) = (camera.Right * (far * (0.0024f + (band ? 0.012f * U(4) : 0))), camera.Up * (far * 0.0024f));
            var (tone, light) = (0.42f + 0.40f * U(3), much * (band ? 0.34f : 0.26f + 0.34f * U(5)));
            var colour = new Vector3(tone * 0.86f, tone * 0.95f, tone * 1.08f);
            Four(At(at - r - u, colour, light), At(at + r - u, colour, light), At(at + r + u, colour, light), At(at - r + u, colour, light));
        }
    }

    // --- the glitch storm ---
    // About what the town's own sky looks like at a height over the horizon: gold, then red and purple, then the dark blue
    private static Vector3 SlumTone(float up)
    {
        up = MathF.Abs(up);
        ReadOnlySpan<(float Up, Vector3 Tone)> tones = [(0, new(0.98f, 0.90f, 0.68f)), (0.07f, new(0.70f, 0.66f, 0.44f)), (0.16f, new(0.78f, 0.46f, 0.36f)), (0.28f, new(0.40f, 0.20f, 0.38f)), (0.48f, new(0.11f, 0.08f, 0.22f)), (0.8f, new(0.03f, 0.045f, 0.12f))];
        for (var i = 1; i < tones.Length; i++) if (up < tones[i].Up) return Vector3.Lerp(tones[i - 1].Tone, tones[i].Tone, (up - tones[i - 1].Up) / (tones[i].Up - tones[i - 1].Up));
        return tones[^1].Tone;
    }

    // A piece of the sky between two sides and two heights
    private void Piece(Town town, Camera camera, float left, float low, float wide, float high, Vector3 a, Vector3 b, float light, float depth = 0.93f)
    {
        if (!camera.Facing(town.Pin(camera.Eye, Direction(left + wide / 2, low + high / 2)), MathF.Max(wide, high) * 0.6f)) return;
        Corner C(float x, float y, Vector3 c) => OnSky(town, camera, Direction(left + wide * x, low + high * y), c, light, depth);
        var steps = Math.Max(1, (int)(wide / 0.22f));
        for (var s = 0; s < steps; s++) { var (x0, x1) = (s / (float)steps, (s + 1f) / steps); Four(C(x0, 0, Vector3.Lerp(a, b, x0)), C(x1, 0, Vector3.Lerp(a, b, x1)), C(x1, 1, Vector3.Lerp(a, b, x1)), C(x0, 1, Vector3.Lerp(a, b, x0))); }
    }

    private void Torn(Town town, Camera camera, double time, float much)
    {
        // fits: for a second or two it is all wrong, then it nearly holds
        var fit = Ease(Math.Clamp(0.5f + 0.9f * MathF.Sin((float)(time * 0.9 % Math.Tau)) * MathF.Sin((float)(time * 0.37 % Math.Tau)) + 0.25f * MathF.Sin((float)(time * 2.3 % Math.Tau)), 0.12f, 1));
        for (var i = 0; i < 90; i++)                                      // blocks of the wrong colour
        {
            var each = 0.16 + 0.55 * V(i, 800);
            var tick = Tick(time + i * 0.31, each);
            float U(int k) => Weather.Unit(Weather.Mix(tick * 100L + i, 801 + k));
            if (U(0) > (0.12f + 0.50f * fit) * much) continue;
            const float unit = 0.036f;
            var colour = (int)(U(1) * 5) switch { 0 => new(0.08f, 0.86f, 0.84f), 1 => new(0.92f, 0.14f, 0.62f), 2 => new(0.90f, 0.90f, 1), 3 => new(0.02f, 0.02f, 0.05f), _ => new Vector3(0.36f, 0.16f, 0.82f) };
            Piece(town, camera, MathF.Floor(U(2) * 174) * unit, MathF.Floor(U(3) * U(3) * 30 - 3) * unit, unit * (1 + MathF.Floor(8 * U(4) * U(4))), unit * (U(5) > 0.75f ? 2 : U(5) > 0.35f ? 1 : 0.4f), colour, colour, (0.16f + 0.30f * U(6)) * much);
        }
        for (var i = 0; i < 26; i++)                                      // strips of the sky that slip to the side, with a red and a blue edge
        {
            var tick = Tick(time + i * 0.17, 0.11 + 0.3 * V(i, 810));
            float U(int k) => Weather.Unit(Weather.Mix(tick * 100L + i, 811 + k));
            if (U(0) > fit * 0.75f * much) continue;
            var (left, low, wide, high) = (U(1) * MathF.Tau, -0.12f + 0.95f * U(2) * U(2), 0.35f + 1.1f * U(3), 0.007f + 0.030f * U(4) * U(4));
            var from = low + 0.34f * (U(5) - 0.5f);
            Piece(town, camera, left, low, wide, high, SlumTone(from), SlumTone(from + 0.12f * (U(6) - 0.5f)), 0.88f * much, 0.925f);
            Piece(town, camera, left - 0.022f, low, 0.022f, high, new(1, 0.1f, 0.25f), new(1, 0.1f, 0.25f), 0.7f * much, 0.92f);
            Piece(town, camera, left + wide, low, 0.022f, high, new(0.1f, 0.6f, 1), new(0.1f, 0.6f, 1), 0.7f * much, 0.92f);
        }
    }

    // Lightning in square steps, down past the town into the void
    private void SquareBolt(Camera camera, ulong seed, float light, float age)
    {
        float U(int k) => Weather.Unit(Weather.Mix((long)(seed >> 1), 10 + k));
        var foot = Slum.Struck(seed);
        var side = Vector3.Normalize(new Vector3(-foot.Y, foot.X, 0));
        if (!camera.Sees(foot + new Vector3(0, 0, 1800), 5200)) return;
        var (glow, hot) = (new Vector3(0.66f, 0.42f, 1), new Vector3(0.96f, 0.93f, 1));
        const float unit = 170;
        void Bar(float x0, float z0, float x1, float z1, float half, Vector3 c, float a)
        {
            Corner C(float x, float z) => At(foot + side * x + new Vector3(0, 0, z), c, a);
            var (l, r, b, t) = (MathF.Min(x0, x1) - half, MathF.Max(x0, x1) + half, MathF.Min(z0, z1) - half, MathF.Max(z0, z1) + half);
            Four(C(l, b), C(r, b), C(r, t), C(l, t));
        }
        void Run(float x, float z, float low, float half, int dice, int arms)
        {
            for (var k = 0; z > low && k < 40; k++)
            {
                var (nx, nz) = (x + unit * MathF.Round(5 * (U(dice + 2 * k) - 0.5f)), z - unit * (1 + MathF.Floor(3 * U(dice + 2 * k + 1))));
                Bar(x, z, x, nz, half * 3.4f, glow, 0.20f * light); Bar(x, nz, nx, nz, half * 3.4f, glow, 0.20f * light);
                Bar(x, z, x, nz, half, hot, MathF.Min(1, 1.3f * light)); Bar(x, nz, nx, nz, half, hot, MathF.Min(1, 1.3f * light));
                (x, z) = (nx, nz);
                if (arms > 0 && k is 3 or 6 or 9) Run(x, z, z - 1500, half * 0.5f, dice + 100 * k, 0);
            }
        }
        // it is drawn from top to bottom, quickly
        Run(0, 6200, 6200 - 8600 * Math.Clamp(age / 0.09f, 0.15f, 1), 26, 20, 1);
    }

    // --- Helba's fireworks: bursts of squares, like broken pixels ---
    private static readonly (Vector3 Rim, Vector3 Heart)[] WorkColours = [(new(1, 0.34f, 0.66f), new(1, 0.86f, 0.94f)), (new(0.22f, 0.94f, 0.86f), new(0.90f, 1, 1)), (new(1, 0.78f, 0.26f), new(1, 0.98f, 0.84f)), (new(0.56f, 0.44f, 1), new(0.90f, 0.86f, 1)), (new(0.36f, 1, 0.46f), new(0.92f, 1, 0.90f)), (new(1, 0.42f, 0.22f), new(1, 0.92f, 0.76f))];
    private readonly HashSet<(float, float)> _cells = [];
    private const float SquareRise = 1.2f, SquareBurn = 3.6f;
    private void SquareWorks(Camera camera, double time, IEnumerable<Shell> shells, float much)
    {
        const float rise = SquareRise, burn = SquareBurn, away = 6900;
        foreach (var shell in shells)
        {
            if (LiaRoom < 1700) { NoRoom++; return; }
            if (Weather.Unit(shell.Seed) > much * 1.3f) continue;
            var middle = new Vector3(0, 0, shell.Year ? 900 : 300) + shell.Way * away;
            var size = shell.Year ? 760 + 900 * shell.Big : 1225 + 1360 * shell.Big;
            if (!camera.Sees(middle, size * 1.6f)) continue;
            var flat = Vector3.Normalize(new Vector3(shell.Way.X, shell.Way.Y, 0));
            var (right, up) = (new Vector3(flat.Y, -flat.X, 0), Vector3.UnitZ);
            var (rim, heart) = WorkColours[(int)((shell.Seed >> 8) % (ulong)WorkColours.Length)];
            float U(int k) => Weather.Unit(Weather.Mix((long)(shell.Seed >> 1), k));
            void Dot(float x, float y, float half, Vector3 colour, float light)
            {
                if (light < 0.02f) return;
                Corner C(float a, float b) => At(middle + right * (x + a * half) + up * (y + b * half), colour, light);
                Four(C(-1, -1), C(1, -1), C(1, 1), C(-1, 1));
            }
            // twelve pictures a second, on a grid, as in an old game
            var t = (float)(Math.Floor((time - shell.Bursts) * 14) / 14);
            var pixel = size / 17;
            float Snap(float v) => MathF.Round(v / pixel) * pixel;
            if (t < 0)
            {
                for (var k = 0; k < 6; k++) Dot(Snap(pixel * 0.8f * MathF.Sin(t * 9 + k)), Snap(-(middle.Z + 300) * Ease(Math.Clamp(-t / rise, 0, 1)) - k * pixel * 1.5f), pixel * (0.55f - 0.06f * k), Vector3.Lerp(heart, rim, k / 5f), much * 0.9f * (1 - k / 6.5f));
                continue;
            }
            var (spread, light) = (1 - MathF.Exp(-t * 3.4f), much * MathF.Min(1, (burn - t) / 1.7f));
            // the light of it in the air
            for (var k = 0; k < 4; k++)
            {
                var (a, b) = k switch { 0 => (1, 1), 1 => (-1, 1), 2 => (-1, -1), _ => (1, -1) };
                var (c, d) = k switch { 0 => (-1, 1), 1 => (-1, -1), 2 => (1, -1), _ => (1, 1) };
                var r = size * 1.15f;
                Corners.AddRange([At(middle, rim, much * 0.34f * MathF.Exp(-t * 1.5f)), At(middle + (right * a + up * b) * r, rim, 0), At(middle + (right * c + up * d) * r, rim, 0)]);
            }
            var fall = 95 * t * t;
            if (shell.Year && shell.Sign >= 0)
            {
                // the New Year's: a sign, drawn with squares on the same grid, with a frame of squares that flies apart around it
                var colour = Shapes[shell.Sign].Colour;
                _cells.Clear();
                foreach (var p in SparkPlaces.Value[shell.Many ? 1 : 3][shell.Sign])
                {
                    var (x, y) = (MathF.Round(p.X * 9 * 1.1f), MathF.Round(p.Y * 9 * 1.1f));
                    if (!_cells.Add((x, y))) continue;
                    var id = (int)(x * 50 + y);
                    if (Weather.Unit(Weather.Mix((long)(shell.Seed >> 1) + id, 300 + (int)(t * 14))) < Math.Clamp((t - 2.0f) / 2.0f, 0.01f, 0.85f)) continue;
                    Dot(Snap(x * pixel * 1.7f * spread), Snap(y * pixel * 1.7f * spread - fall * 0.5f), pixel * 0.74f, Vector3.Lerp(Vector3.Lerp(colour, Vector3.One, 0.75f), colour, Math.Clamp(t * 0.9f, 0, 1)), light);
                }
                if (t < 1.6f) for (var k = 0; k < 28; k++)
                {
                    var (edge, on) = (k * 4 / 28, k * 4f / 28 % 1 * 2 - 1);
                    var (x, y) = edge switch { 0 => (on, 1f), 1 => (1f, -on), 2 => (-on, -1f), _ => (-1f, on) };
                    var r = size * (1 - MathF.Exp(-t * 2.4f)) * (1.25f + 0.15f * U(400 + k));
                    Dot(Snap(x * r), Snap(y * r - fall), pixel * 0.5f, rim, light * Math.Clamp((1.6f - t) / 0.8f, 0, 1));
                }
                continue;
            }
            for (var ring = 0; ring < 6; ring++)
            {
                var (share, many) = ((ring + 1) / 6f, 4 * (2 + ring));
                if ((shell.Sign == 1 || shell.Year) && ring % 2 == 0) continue;            // only frames, one in the other
                for (var k = 0; k < many; k++)
                {
                    // once around a square
                    var (edge, on) = (k * 4 / many, k * 4f / many % 1 * 2 - 1);
                    var (x, y) = edge switch { 0 => (on, 1f), 1 => (1f, -on), 2 => (-on, -1f), _ => (-1f, on) };
                    if (shell.Sign == 2 || shell.Year && shell.Seed % 2 == 0) (x, y) = ((x + y) * 0.72f, (y - x) * 0.72f);      // on its corner
                    var id = ring * 40 + k;
                    // towards the end more and more of them are missing
                    if (Weather.Unit(Weather.Mix((long)(shell.Seed >> 1) + id, 300 + (int)(t * 14))) < Math.Clamp((t - 1.4f) / 2.6f, 0.02f, 0.85f)) continue;
                    var r = size * share * spread * (0.96f + 0.08f * U(400 + id));
                    Dot(Snap(x * r), Snap(y * r - fall * (0.7f + 0.6f * U(600 + id))), pixel * (0.86f - 0.40f * share) * (1 - 0.35f * t / burn), Vector3.Lerp(heart, rim, MathF.Min(1, share * 0.8f + t * 0.35f)), light);
                }
            }
        }
    }

    // --- borrowed sky: pieces of the other root towns' skies hang between its own ---
    private static Vector3 Elsewhere(int which, float around, float up, float t)
    {
        var u = Math.Clamp(up / 1.1f, 0, 1);
        switch (which)
        {
            case 0: return Vector3.Lerp(new(1, 0.62f, 0.32f), new(0.52f, 0.28f, 0.46f), u);                                                  // Mac Anu at sunset
            case 1:                                                                                                                       // over Fort Ouph by day
            {
                var cloud = Math.Clamp(MathF.Sin(around * 7 + t * 0.05f + 2 * MathF.Sin(up * 9)) * MathF.Sin(up * 13 + around * 3) * 1.6f - 0.35f, 0, 1);
                return Vector3.Lerp(Vector3.Lerp(new(0.66f, 0.82f, 0.97f), new(0.20f, 0.44f, 0.84f), u), new(0.96f, 0.97f, 1), cloud * 0.85f);
            }
            case 2:                                                                                                                       // the aurora of Dun Loireag
            {
                var band = up - 0.48f - 0.10f * MathF.Sin(around * 5 + t * 0.12f);
                return new Vector3(0.03f, 0.05f, 0.14f) + new Vector3(0.14f, 0.86f, 0.52f) * (MathF.Exp(-band * band / 0.022f) * (0.7f + 0.3f * MathF.Sin(around * 31 + t * 0.6f)));
            }
            case 3: return Vector3.Lerp(new(0.20f, 0.13f, 0.42f), new(0.05f, 0.06f, 0.20f), u);                                              // Carmina's night
            default:                                                                                                                      // the red clouds over Lia Fail
            {
                var glow = MathF.Max(0, MathF.Sin(around * 4 + 1) * MathF.Sin(up * 6 + around * 2));
                return Vector3.Lerp(new(0.36f, 0.12f, 0.06f), new(0.10f, 0.04f, 0.06f), u) + new Vector3(0.62f, 0.26f, 0.06f) * (glow * glow);
            }
        }
    }

    private void Borrowed(Town town, Camera camera, double time, float much)
    {
        const int across = 34;
        const float unit = MathF.Tau / across;
        var t = (float)(time % 36000);
        for (var y = -3; y < 8; y++)
            for (var x = 0; x < across; x++)
            {
                var i = (y + 10) * 100 + x;
                var each = 16 + 30 * V(i, 820);
                var now = time / each + V(i, 821);
                var (turn, age) = ((long)Math.Floor(now), (float)((now - Math.Floor(now)) * each));
                var dice = Weather.Unit(Weather.Mix(turn * 10000 + i, 822));
                if (dice > 0.56f * much) continue;
                // it comes and goes with a flicker
                var edge = MathF.Min(age, (float)each - age);
                if (edge < 0.45f && V(Tick(time, 0.06), 823 + i) < 0.5f) continue;
                var (left, low) = (x * unit, y * unit);
                if (!camera.Facing(town.Pin(camera.Eye, Direction(left + unit / 2, low + unit / 2)), unit * 0.75f)) continue;
                var which = (int)(Weather.Mix(turn * 10000 + i, 824) % 5);
                const int fine = 3;
                Corner C(float a, float b) => OnSky(town, camera, Direction(left + unit * a, low + unit * b), Elsewhere(which, left + unit * a, MathF.Max(0, low + unit * b), t), 0.94f, 0.935f);
                for (var a = 0; a < fine; a++) for (var b = 0; b < fine; b++) Four(C(a / 3f, b / 3f), C((a + 1) / 3f, b / 3f), C((a + 1) / 3f, (b + 1) / 3f), C(a / 3f, (b + 1) / 3f));
                if (which is 2 or 3)                                      // stars belong into those
                    for (var s = 0; s < 5; s++) { var (sx, sy) = (V(i, 830 + s), V(i, 840 + s)); Piece(town, camera, left + unit * sx * 0.96f, low + unit * sy * 0.96f, 0.0028f, 0.0028f, Vector3.One, Vector3.One, 0.8f, 0.93f); }
                var (cyan, thin) = (new Vector3(0.40f, 0.95f, 0.92f), 0.0032f);
                Piece(town, camera, left, low, unit, thin, cyan, cyan, 0.42f, 0.925f); Piece(town, camera, left, low + unit - thin, unit, thin, cyan, cyan, 0.42f, 0.925f);
                Piece(town, camera, left, low, thin, unit, cyan, cyan, 0.42f, 0.925f); Piece(town, camera, left + unit - thin, low, thin, unit, cyan, cyan, 0.42f, 0.925f);
            }
    }

    // --- unfinished world: the sky doesn't load. Only its bare grid is there; piece by piece the real one comes in from below, gets stuck, and all of it drops out again ---
    private void Unfinished(Town town, Camera camera, double time, float much)
    {
        const int across = 48, down = -9, up = 12;
        const float unit = MathF.Tau / across;
        const double round = 46;
        var turn = (long)Math.Floor(time / round);
        var t = (float)(time - turn * round);
        var got = 0.10f + 0.62f * Ease(Math.Clamp(t / 30, 0, 1));           // how high it gets, of all rows
        var stuck = t is > 31 and < 38;
        var fails = Math.Clamp((t - 38) / 1.3f, 0, 1);
        var pulse = 0.85f + 0.15f * MathF.Sin((float)(time * 2.1 % Math.Tau));
        for (var y = down; y < up; y++)
            for (var x = 0; x < across; x++)
            {
                var (left, low) = (x * unit, y * unit);
                if (!camera.Facing(town.Pin(camera.Eye, Direction(left + unit / 2, low + unit / 2)), unit * 0.8f)) continue;
                var i = (y + 20) * 100 + x;
                var row = Math.Max(0, y + 1) / (float)(up + 1);
                var there = row * 0.80f + 0.34f * V(turn * 5000 + i, 850);
                var loaded = there < got && V(turn * 5000 + i, 851) > fails;
                if (stuck && there > got - 0.05f && V(Tick(time, 0.12), 852 + i) < 0.5f) loaded = !loaded;      // it tries again and again
                if (V(i, 853) > much * 1.02f) loaded = true;               // as this weather comes and goes
                Corner C(float a, float b, Vector3 c, float l, float depth) => OnSky(town, camera, Direction(left + unit * a, low + unit * b), c, l, depth);
                if (!loaded)
                {
                    var dark = new Vector3(0.012f, 0.020f, 0.042f);
                    if (there > got && there < got + 0.02f && t < 31) dark = new(0.05f, 0.22f, 0.26f);              // the one that is loading
                    if (fails is > 0 and < 1 && V(Tick(time, 0.07), 854 + i) < 0.10f) dark = new(0.52f, 0.05f, 0.14f);
                    Four(C(0, 0, dark, 0.985f, 0.95f), C(1, 0, dark, 0.985f, 0.95f), C(1, 1, dark, 0.985f, 0.95f), C(0, 1, dark, 0.985f, 0.95f));
                }
                var line = loaded ? 0.12f : 0.62f * pulse * (1 - 0.35f * Math.Clamp(row, 0, 1));
                var (blue, thin) = (new Vector3(0.16f, 0.80f, 0.88f), y > 9 ? 0.05f : 0.026f);
                line *= much;
                Four(C(0, -thin, blue, line, 0.94f), C(1, -thin, blue, line, 0.94f), C(1, thin, blue, line, 0.94f), C(0, thin, blue, line, 0.94f));
                Four(C(-thin, 0, blue, line, 0.94f), C(thin, 0, blue, line, 0.94f), C(thin, 1, blue, line, 0.94f), C(-thin, 1, blue, line, 0.94f));
            }
    }

    // --- the Mad Grass ---
    private readonly List<(float Far, int Corner)> _faces = [];
    private void MadGrass(Camera camera, double since)
    {
        if (Grass.Model is not { } model) return;
        foreach (var f in Slum.Pack.Where(f => since > f.From - 5 && since < f.From + 120).OrderByDescending(f => Vector3.DistanceSquared(Slum.Place(f, since).At, camera.Eye)))
        {
            var (now, was) = (Slum.Place(f, since), Slum.Place(f, since - Step));
            if (now.Part is < 0 or > 1 || !camera.Sees(now.At, 260 * f.Size)) continue;
            var seen = Math.Clamp(MathF.Min(now.Part, 1 - now.Part) * 14, 0, 1);
            var (body, before) = (model.Pose(f, since), model.Pose(f, since - Step, true));
            Vector3 On(Vector3 p, in (Vector3 At, Vector3 X, Vector3 Y, Vector3 Z, float Part) place) { p = (p - Grass.Middle) * f.Size; return place.At + place.X * p.X + place.Y * p.Y + place.Z * p.Z; }
            _faces.Clear();
            var most = LiaRoom / 3 - 1;
            for (var k = 0; k < body.Length; k++) (body[k], before[k]) = (On(body[k], now), On(before[k], was));
            for (var k = 0; k < model.Faces.Length; k += 3)
            {
                var (a, b, c) = (body[model.Faces[k]], body[model.Faces[k + 1]], body[model.Faces[k + 2]]);
                _faces.Add((Vector3.DistanceSquared((a + b + c) / 3, camera.Eye), k));
            }
            _faces.Sort((a, b) => b.Far.CompareTo(a.Far));
            foreach (var (_, k) in _faces)
            {
                var (ia, ib, ic) = (model.Faces[k], model.Faces[k + 1], model.Faces[k + 2]);
                var out_ = Vector3.Cross(body[ib] - body[ia], body[ic] - body[ia]);
                if (Vector3.Dot(out_, camera.Eye - body[ia]) < 0 || out_.LengthSquared() < 1e-6f || most-- <= 0) continue;
                out_ = Vector3.Normalize(out_);
                // the purple sky from above, the lamps of the town from below
                var light = new Vector3(0.62f, 0.56f, 0.74f) * (0.55f + 0.45f * out_.Z) + new Vector3(0.82f, 0.66f, 0.44f) * (0.5f - 0.5f * out_.Z) + new Vector3(0.16f);
                Corner C(int i) { var by = body[i] - before[i]; return At(body[i], model.Colours[i] * light, seen) with { DX = by.X, DY = by.Y, DZ = by.Z }; }
                Corners.AddRange([C(ia), C(ib), C(ic)]);
            }
        }
    }
}
