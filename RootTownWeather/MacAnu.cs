using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;

namespace RootTownWeather;

// Mac Anu's own: a blue sky by day, lights in the windows and lanterns at night, mist on the canals at dawn, rings on the water in the rain.
public sealed partial class Sky
{
    private const int BlueAcross = 20, BlueUp = 6, MistSheets = 5, MistCells = 14, Rings = 40, RingSides = 12, PaneCorners = 2700, CanalSheets = 15;
    // What Canal takes at most: windows and lanterns at night; mist and rain are never there together
    private const int RingCorners = Rings * RingSides * 6, CanalCorners = PaneCorners + 36 * 8 * 3 + AllLampCorners + RingCorners;
    private const int LanternsAndLamps = 36 * 8 * 3 + AllLampCorners;
    private const float Water = -72;
    /// <summary>Where the bell of the clock tower hangs.</summary>
    public static readonly Vector3 Tower = new(0, -6590, 1900);

    /// <summary>How much mist lies on the canals: from the end of the night until some time after sunrise, on seven mornings of ten, not in the rain.</summary>
    public static float Mist(Air air)
    {
        var h = air.Hour;
        if (Weather.Mix(h.Evening ? h.Day - 1 : h.Day, 71) % 10 >= 7) return 0;
        var since = h.SinceSunrise > Hour.Whole / 2 ? h.SinceSunrise - Hour.Whole : h.SinceSunrise;       // before sunrise it counts down
        return (float)(Math.Clamp((since + 2700) / 1200, 0, 1) * Math.Clamp((2700 - since) / 1500, 0, 1)) * (1 - air.Much(Look.Rain));
    }

    private void Blue(Town town, Camera camera, double time, float much)
    {
        if (much < 0.01f) return;
        var drift = (float)(time * 0.0012 % 1000);
        Corner C(int x, int y)
        {
            var u = y / (float)BlueUp;
            var way = Direction((x % BlueAcross) * MathF.Tau / BlueAcross, -0.06f + (MathF.PI / 2 + 0.06f) * u);
            var colour = Vector3.Lerp(new(0.66f, 0.80f, 0.94f), new(0.13f, 0.36f, 0.76f), MathF.Pow(u, 0.55f));
            var thin = 0.10f * Noise(new Vector3(way.X * 3 + drift, way.Y * 3, way.Z * 2));
            return OnSky(town, camera, way, colour, much * Math.Clamp(0.76f + thin, 0, 1), 0.935f);
        }
        for (var y = 0; y < BlueUp; y++)
            for (var x = 0; x < BlueAcross; x++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
    }

    private void Canal(Town town, Camera camera, double time, Air air, float rain)
    {
        if (rain > 0.01f) { Lights(_ => RingsOnWater(camera, time, rain, air.Lit(new(0.85f, 0.90f, 0.95f), new(0.45f, 0.52f, 0.68f)), true)); RingsOnWater(camera, time, rain, air.Lit(new(0.85f, 0.90f, 0.95f), new(0.45f, 0.52f, 0.68f)), false); }
        var night = Math.Clamp(air.Hour.Night + 0.15f * rain, 0, 1);
        if (night > 0.05f)
        {
            Lights(room => LitPanes(camera, air, night, Panes.Value, room - LanternsAndLamps, 9000));
            if (air.Much(Look.Fog) <= 0.003f) { Lights(room => LampLight(camera, night, 0, Math.Min(AllLampCorners, room))); Lights(room => Lanterns(camera, time, night, 0, room)); }
        }
        var mist = Mist(air) * (1 - air.Much(Look.Fog));
        if (mist > 0.01f) MistOnWater(camera, time, mist, air.Lit(new(0.90f, 0.92f, 0.95f), new(0.16f, 0.19f, 0.28f)));
    }

    // --- windows ---
    private readonly record struct Pane(Vector3 Middle, Vector3[] Corners, float On, float Off, Vector3 Colour, Vector3[] Bars);
    private static readonly Lazy<Pane[]> Panes = new(() => MakePanes(RootTownWeather.Windows.Panes, 0.42f, 0.35f)), FortPanes = new(() => MakePanes(FortWindows.Panes, 0.40f, 0.70f));

    // Every window has its own evening: some never light up, most go dark while the night goes on, a few stay lit until morning
    private static Pane[] MakePanes(string text, float some, float allNight)
    {
        using var packed = new ZLibStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress);
        using var all = new MemoryStream();
        packed.CopyTo(all);
        var (data, at, panes) = (all.ToArray(), 0, new List<Pane>());
        for (var n = 0; at < data.Length; n++)
        {
            var corners = new Vector3[data[at++] * 3];
            var numbers = MemoryMarshal.Cast<byte, short>(data.AsSpan(at, corners.Length * 6));
            at += corners.Length * 6;
            var middle = Vector3.Zero;
            for (var i = 0; i < corners.Length; i++) middle += corners[i] = new(numbers[3 * i], numbers[3 * i + 1], numbers[3 * i + 2]);
            float U(int k) => Weather.Unit(Weather.Mix(n, 200 + k));
            if (U(0) > some) continue;
            var colour = U(1) switch { < 0.55f => new Vector3(1, 0.74f, 0.36f), < 0.85f => new(1, 0.62f, 0.27f), _ => new(1, 0.86f, 0.58f) };
            panes.Add(new(middle / corners.Length, corners, -1500 + 2400 * U(2), U(3) < allNight ? 99999 : 3600 + 9000 * U(4), colour * (0.8f + 0.2f * U(5)), MakeBars(corners)));
        }
        return [.. panes];
    }

    // The bars between the panes, so that a lit window is no plain rectangle from nearby: four corners each. Wide ones have two upright and one across, tall ones the other way round
    private static Vector3[] MakeBars(Vector3[] corners)
    {
        var out_ = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);
        var side = new Vector3(-out_.Y, out_.X, 0);
        if (side.Length() < 0.9f * out_.Length() || out_.Length() < 1) return [];         // not in an upright wall
        side = Vector3.Normalize(side);
        out_ = Vector3.Normalize(out_);
        var o = corners[0];
        if (corners.Any(c => MathF.Abs(Vector3.Dot(c - o, out_)) > 4)) return [];        // bent
        var (a, b) = (corners.Min(c => Vector3.Dot(c - o, side)), corners.Max(c => Vector3.Dot(c - o, side)));
        var (low, high) = (corners.Min(c => c.Z), corners.Max(c => c.Z));
        var (wide, tall) = (b - a, high - low);
        if (wide < 12 || tall < 12) return [];
        var half = MathF.Min(wide, tall) * 0.045f;
        Vector3 P(float x, float z) => new(o.X + side.X * x, o.Y + side.Y * x, z);
        List<Vector3> bars = [];
        void Bar(float x0, float x1, float z0, float z1) => bars.AddRange([P(x0, z0), P(x1, z0), P(x1, z1), P(x0, z1)]);
        var (ups, across) = wide > tall ? (2, 1) : (1, 2);
        // first one of each kind: all that is drawn from afar
        void Up(int k) => Bar(a + wide * k / (ups + 1) - half, a + wide * k / (ups + 1) + half, low, high);
        void Across(int k) => Bar(a, b, low + tall * k / (across + 1) - half, low + tall * k / (across + 1) + half);
        Up(1); Across(1);
        for (var k = 2; k <= ups; k++) Up(k);
        for (var k = 2; k <= across; k++) Across(k);
        return [.. bars];
    }

    private void LitPanes(Camera camera, Air air, float night, Pane[] panes, int room, float farthest)
    {
        const float bars = 7500;                                          // nearer than this with their bars
        var since = (float)(air.Hour.SinceSunrise - Hour.Light - Hour.Between);   // since it got dark; dusk is before that
        var most = Corners.Count + room;
        for (var pass = 0; pass < 3; pass++)                              // the near ones first, in case not all fit
            foreach (var p in panes)
            {
                var way = p.Middle - camera.Eye;
                var far = way.Length();
                if (pass != (far < 2500 ? 0 : far < 5000 ? 1 : 2) || far > farthest || Vector3.Dot(way, camera.Ahead) < -100 || !camera.Facing(way / far, 0.06f)) continue;
                var lit = Math.Clamp((since - p.On) / 20, 0, 1) * Math.Clamp((p.Off - since) / 20, 0, 1) * Math.Clamp(night * 3, 0, 1);
                if (lit <= 0) continue;
                // the bars go with their window or not at all, or it would be a plain yellow sheet. From afar one each way is enough
                var fine = far < 3000;
                var bar = far > bars ? 0 : fine ? p.Bars.Length : Math.Min(p.Bars.Length, 8);
                if (Corners.Count + p.Corners.Length + bar / 4 * 6 > most) return;
                var seen = (0.72f - 0.10f * Math.Clamp((far - 3000) / 4000, 0, 1)) * lit;
                foreach (var c in p.Corners) Corners.Add(At(c + (camera.Eye - c) * (0.004f + 2 / far), p.Colour, seen));     // just in front of the wall
                Corner B(Vector3 c) => At(c + (camera.Eye - c) * (0.0046f + 2 / far), new(0.13f, 0.08f, 0.05f), 0.85f * lit * Math.Clamp((bars - far) / 2500, 0, 1));
                for (var i = 0; i < bar; i += 4) Four(B(p.Bars[i]), B(p.Bars[i + 1]), B(p.Bars[i + 2]), B(p.Bars[i + 3]));
            }
    }

    // Fort Ouph: small windows and arches in all the towers, and a soft glow around those that stay lit
    private static readonly Lazy<short[]> FortGlow = new(() => [.. FortPanes.Value.Where(p => p.Off > 90000)
        .GroupBy(p => ((int)MathF.Floor(p.Middle.X / 550), (int)MathF.Floor(p.Middle.Y / 550), (int)MathF.Floor(p.Middle.Z / 450)))
        .SelectMany(g =>
        {
            var at = g.Aggregate(Vector3.Zero, (a, p) => a + p.Middle) / g.Count();
            return new[] { (short)at.X, (short)at.Y, (short)at.Z, (short)0, (short)0, (short)100, (short)72, (short)38, (short)(g.Count() * 10) };
        })]);
    private const int FortSpots = 2400, FortCorners = 1500 + 40 * 24;

    private void Fort(Camera camera, Air air, float bank, int room)
    {
        if (room < 60) return;
        var spots = Math.Min(FortSpots, room / 2);
        LitPanes(camera, air, air.Hour.Night * (1 - 0.55f * bank), FortPanes.Value, room - spots, 24000);
        Windows(FortGlow.Value, bank > 0 ? Towns.FortOuph.FogTo * (6 - 4 * bank) : 24000, camera, air.Hour.Night * (1.9f + 0.5f * bank), spots);
    }

    // --- lanterns: a soft light around each ---
    // In fog they are drawn over it, with a wider and softer glow
    private void Lanterns(Camera camera, double time, float night, float fog, int room = 9999)
    {
        var most = Corners.Count + room;
        void Halo(Vector3 at, float size, float light, int n)
        {
            var way = at - camera.Eye;
            var far = way.Length();
            if (far < 60 || Corners.Count + 24 > most || !camera.Facing(way / far, 0.1f + size / far)) return;
            var middle = at - way * (MathF.Min(60, far * 0.3f) / far);
            light *= night * (1 - fog * (1 - MathF.Max(0.3f, MathF.Exp(-MathF.Max(0, far - 600) / 3500)))) * Between(far, fog) * (1 + 0.05f * MathF.Sin((float)(time * 5.3 % Math.Tau) + n) + 0.04f * MathF.Sin((float)(time * 11.7 % Math.Tau) + 2.3f * n));
            Corner C(int k, float r, float a) { var (s, c) = MathF.SinCos(k * MathF.Tau / 8); return At(middle + (camera.Right * c + camera.Up * s) * (size * r), a > 0 ? new(1, 0.86f, 0.55f) : new(1, 0.62f, 0.25f), a * light); }
            for (var k = 0; k < 8; k++) Corners.AddRange([C(0, 0, 0.62f), C(k, 1, 0), C(k + 1, 1, 0)]);
        }
        var i = 0;
        foreach (var (x, y, z) in RootTownWeather.Windows.Lanterns) Halo(new(x, y, z - 25), 105 + 175 * fog, 1, i++);
        Halo(new(1800, 0, 600), 330 + 270 * fog, 0.9f, i++); Halo(new(-1817, -13, 607), 330 + 270 * fog, 0.9f, i++); Halo(new(0, -5400, 1005), 330 + 270 * fog, 0.9f, i);
    }

    // In fog a glow is as strong as the fog between it and the eye: right beside a lamp there is hardly any, else it would cover the whole picture
    private static float Between(float far, float fog) => 1 - fog * (1 - Math.Clamp((far - 100) / 1300, 0.12f, 1));

    // The soft light of a lamp: a wide faint glow around it, and a warm pool on the ground below, cut off where the ground ends (dev/pools.py)
    private const int LampSides = 16, LampCorners = LampSides * 9 + 10 * 3, AllLampCorners = 9 * LampCorners;
    private readonly List<(int I, float Far)> _lamps = [];
    private void LampLight(Camera camera, float night, float fog, int room)
    {
        _lamps.Clear();
        for (var i = 0; i < LampPools.All.Length; i++)
        {
            var l = LampPools.All[i];
            var way = new Vector3(l.X, l.Y, 0.5f * (l.Z + l.Ground)) - camera.Eye;
            var far = way.Length();
            if (far < 9000 && (far < 700 || camera.Facing(way / far, 0.05f + 520 / far))) _lamps.Add((i, far));
        }
        _lamps.Sort((a, b) => a.Far.CompareTo(b.Far));
        for (var n = Math.Min(_lamps.Count, room / LampCorners) - 1; n >= 0; n--)
        {
            var (i, far) = _lamps[n];
            var l = LampPools.All[i];
            // softly gone before the count of lamps could make one pop
            var light = night * Math.Clamp((9000 - far) / 3000, 0, 1) * (1 - fog * (1 - MathF.Max(0.25f, MathF.Exp(-MathF.Max(0, far - 600) / 3000))));
            if (light < 0.01f) continue;
            // Right on the ground, drawn a hair towards the eye along the line of sight: so it cannot seem to float, from however low or far one looks
            var near = 0.003f + 1.6f / MathF.Max(60, far);
            Corner P(int k, int ring)
            {
                k %= LampSides;
                var r = ring switch { 0 => 0, 1 => MathF.Min(l.Reach[k], 210), _ => l.Reach[k] };
                var (s, c) = MathF.SinCos(k * MathF.Tau / LampSides);
                var a = 1 - r / 520;
                var on = new Vector3(l.X + c * r, l.Y + s * r, l.Ground);
                return At(on + (camera.Eye - on) * near, new(1, 0.70f, 0.34f), 0.40f * a * a * light);
            }
            for (var k = 0; k < LampSides; k++) { Corners.AddRange([P(k, 0), P(k, 1), P(k + 1, 1)]); Four(P(k, 1), P(k, 2), P(k + 1, 2), P(k + 1, 1)); }
            Vector3 at = new(l.X, l.Y, l.Z - 20);
            var way = at - camera.Eye;
            far = MathF.Max(1, way.Length());
            var thin = Between(far, fog);
            var middle = at - way * (MathF.Min(120, far * 0.3f) / far);
            Corner H(int k, float r, float a) { var (s, c) = MathF.SinCos(k * MathF.Tau / 10); return At(middle + (camera.Right * c + camera.Up * s) * (r * (360 + 140 * fog)), new(1, 0.70f, 0.34f), a * light * thin); }
            for (var k = 0; k < 10; k++) Corners.AddRange([H(0, 0, 0.20f), H(k, 1, 0), H(k + 1, 1, 0)]);
        }
    }

    // --- rain on the water ---
    private void RingsOnWater(Camera camera, double time, float much, Vector3 colour, bool distant)
    {
        // near ones, and coarser ones over the canals farther off
        var (box, many, most, sides, ahead) = distant ? (7000f, 700, 90, RingSides / 2, 2600f) : (2400f, 260, Rings, RingSides, 700f);
        var drawn = 0;
        for (var i = distant ? 1000 : 0; i < (distant ? 1000 + many : many) && drawn < most; i++)
        {
            var life = 0.9 + 0.5 * Weather.Unit(Weather.Mix(i, 300));
            var count = (long)Math.Floor(time / life + i * 0.37);
            var t = (float)(time / life + i * 0.37 - count);
            float U(int k) => Weather.Unit(Weather.Mix(count * 260 + i, 301 + k));
            if (U(2) > much) continue;
            float Near(float at, float eye) => at + MathF.Round((eye - at) / box) * box;
            var middle = new Vector3(Near(U(0) * box, camera.Eye.X + camera.Ahead.X * ahead), Near(U(1) * box, camera.Eye.Y + camera.Ahead.Y * ahead), Water);
            var way = middle - camera.Eye;
            var far = way.Length();
            if (!camera.Facing(way / far, 0.05f) || distant && far < 1300) continue;
            drawn++;
            var (r, wide) = (8 + 46 * t, 5 + far * 0.002f);
            var light = 0.5f * (1 - t) * Math.Clamp((box * 0.75f - far) / 500, 0, 1) * (distant ? 0.8f * Math.Clamp((far - 1300) / 500, 0, 1) : 1);
            Corner C(int k, float q, float a) { var (s, c) = MathF.SinCos(k * MathF.Tau / sides); return At(middle + new Vector3(c, s, 0) * q, colour, a); }
            for (var k = 0; k < sides; k++) Four(C(k, r, 0), C(k, r + wide, light), C(k + 1, r + wide, light), C(k + 1, r, 0));
        }
    }

    // --- mist: thin sheets that lie on the water and creep over the edge of the streets ---
    private void MistOnWater(Camera camera, double time, float much, Vector3 colour)
    {
        const float cell = 620;
        ReadOnlySpan<float> heights = [-62, -30, 14, 60, 115], thick = [0.44f, 0.34f, 0.23f, 0.15f, 0.08f];
        var (x0, y0) = (MathF.Floor(camera.Eye.X / cell) - MistCells / 2, MathF.Floor(camera.Eye.Y / cell) - MistCells / 2);
        var drift = (float)(time * 11 % 100000);
        for (var s = 0; s < MistSheets; s++)
        {
            var (z, a) = (heights[s], thick[s]);
            Corner C(int x, int y)
            {
                var at = new Vector3((x0 + x) * cell, (y0 + y) * cell, z);
                var bank = 0.60f + 1.15f * Noise(new Vector3((at.X + drift) / 1100, (at.Y - 0.6f * drift) / 1100, s * 1.7f + drift / 2300));
                var edge = Math.Clamp((MistCells / 2 * cell - Vector2.Distance(new(at.X, at.Y), new(camera.Eye.X, camera.Eye.Y))) / 1500, 0, 1);
                return At(at, colour, much * a * Math.Clamp(bank, 0.05f, 1.2f) * edge);
            }
            for (var y = 0; y < MistCells; y++)
                for (var x = 0; x < MistCells; x++)
                {
                    var middle = new Vector3((x0 + x + 0.5f) * cell, (y0 + y + 0.5f) * cell, z) - camera.Eye;
                    if (Free < 6 || Vector3.Dot(middle, camera.Ahead) < -cell || middle.Length() > cell * 1.5f && !camera.Facing(Vector3.Normalize(middle), 0.5f * cell / middle.Length() + 0.05f)) continue;
                    Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
                }
        }
    }
}

// The wooden poles in the canals go on far below the water in the game, but its water hides all that is under it, so they looked cut off and as if they floated.
public sealed partial class Sky
{
    private static readonly (float Z, float Light, float Water)[] Under = [(Poles.High, 0.78f, 0), (-104, 0.92f, 0.10f), (-150, 0.80f, 0.32f), (-220, 0.48f, 0.62f), (Poles.Low, 0, 0.9f)];
    private const int PoleCorners = 35 * 4 * 2 * 6;

    /// <summary>Shows them through the water, fading with the depth. What is drawn lies on the water, where the eye would see each spot of the pole through it.</summary>
    private void PolesInWater(Town town, Camera camera, double time, Air air)
    {
        const float far = 7000;
        var eye = camera.Eye;
        if (eye.Z < Water + 30) return;
        var shade = air.Shade(town);
        var water = new Vector3(0.08f, 0.15f, 0.15f) * shade.Water;
        foreach (var (top, deep, painted) in Poles.All)
        {
            var way = new Vector2(top[0] - eye.X, top[1] - eye.Y);
            var off = way.Length();
            if (off > far || off < 40 || !camera.Sees(new(top[0], top[1], -200), 200)) continue;
            way /= off;
            var side = new Vector2(way.Y, -way.X);
            // the pole's two edges as seen from here
            (Vector2 A, Vector2 B) Edges(short[] p)
            {
                var (a, b) = (new Vector2(p[0], p[1]), new Vector2(p[0], p[1]));
                for (var i = 2; i < p.Length; i += 2)
                {
                    var q = new Vector2(p[i], p[i + 1]);
                    if (Vector2.Dot(q, side) < Vector2.Dot(a, side)) a = q;
                    if (Vector2.Dot(q, side) > Vector2.Dot(b, side)) b = q;
                }
                return (a, b);
            }
            var (high, low) = (Edges(top), Edges(deep));
            // each side is painted as bright as the sun of the file made it
            Vector3 Side(int k, float much) => new Vector3(painted[3 * k], painted[3 * k + 1], painted[3 * k + 2]) * (much * much / 255);
            var wood = (Side(way.X < 0 ? 0 : 2, way.X) + Side(way.Y < 0 ? 1 : 3, way.Y)) * 1.35f * shade.Ground;
            var strong = Math.Clamp((far - off) / 2000, 0, 1);
            Corner C(int k, float across)
            {
                var (z, light, wet) = Under[k];
                var u = (z - Poles.High) / (Poles.Low - Poles.High);
                var at = Vector2.Lerp(Vector2.Lerp(high.A, high.B, across), Vector2.Lerp(low.A, low.B, across), u);
                at += side * (5 * u * (float)Math.Sin(time * 1.3 % Math.Tau + top[0] * 0.7 + z * 0.03));     // the water moves
                var spot = new Vector3(at, z);
                var colour = Vector3.Lerp(wood * (across == 0.5f ? 0.92f : 0.72f), water, wet);
                return At(eye + (spot - eye) * ((eye.Z - Water) / (eye.Z - z)), colour, light * strong);
            }
            for (var k = 0; k + 1 < Under.Length; k++)
            {
                Four(C(k, 0), C(k, 0.5f), C(k + 1, 0.5f), C(k + 1, 0));
                Four(C(k, 0.5f), C(k, 1), C(k + 1, 1), C(k + 1, 0.5f));
            }
        }
    }
}
