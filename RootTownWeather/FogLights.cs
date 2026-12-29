using System.Numerics;

namespace RootTownWeather;

// Fog at night is dark, and only shows where a light stands in it: a warm glow that fades outwards, and beams that fall out of the shops' doors. An addon with a night of its own draws the light there itself.
public sealed partial class Sky
{
    private static readonly Vector3 NightFog = new(0.030f, 0.036f, 0.058f), NightBank = new(0.072f, 0.088f, 0.148f);
    private const int GlowSides = 12, GlowSheets = 2, FrontCorners = 36, Beams = 3, BeamSteps = 4, FogLightCorners = 1850;
    private static readonly (float Out, float Light)[] GlowRings = [(0, 1), (0.10f, 0.66f), (0.27f, 0.32f), (0.58f, 0.10f), (1, 0)];
    private void FogLights(Town town, Camera camera, double time, Air air, float fog, int room)
    {
        // while the sun rises or sets there is less room, so each glow is one disc then
        var fine = room >= FogLightCorners;
        room = Math.Min(room, FogLightCorners);
        var night = Math.Clamp((air.Dark - 0.3f) / 0.6f, 0, 1);
        var dark = night * MathF.Max(fog, town.ClearGlow);
        // the doorways first: they cost little
        var fronts = new List<(FogLight, float)>();
        foreach (var front in town.Fronts)
        {
            if (!front.Scenery) continue;                                 // the real shops have lamps of their own inside; a sheet before the door looked like milk from the side
            var at = new Vector3(front.At + front.Out * 90, 190);
            var way = at - camera.Eye;
            var far = way.Length();
            if (far < 60 || room < FrontCorners || !camera.Facing(way / far, 0.08f + 500 / far) || Vector2.Dot(front.Out, new(way.X, way.Y)) > 0) continue;
            var strong = night * (1 - fog + fog * MathF.Max(0.5f, MathF.Exp(-MathF.Max(0, far - 500) / town.FogTo)));
            if (strong < 0.01f) continue;
            Front(front, camera, strong, far);
            room -= FrontCorners;
            fronts.Add((new(at, front.Colour, 760, default), night * (0.12f + 0.88f * fog)));
        }
        // the nearest are drawn for sure, and last
        var all = town.FogLights.Select(l => (Light: l, Much: dark)).Where(l => l.Much > 0.01f).Concat(fronts.Select(f => (Light: f.Item1, Much: f.Item2))).ToList();
        var seen = all.Select(l => (l.Light, l.Much, Way: l.Light.At - camera.Eye)).Select(l => (l.Light, l.Much, l.Way, Far: l.Way.Length()))
            .Where(l => l.Far > 40 && l.Far < town.FogTo * 1.3f && camera.Facing(l.Way / l.Far, 0.08f + l.Light.Size / l.Far)).OrderBy(l => l.Far).ToList();
        var fits = 0;
        for (var left = room; fits < seen.Count && (left -= Needs(seen[fits].Light, Discs(seen[fits].Far, fine))) >= 0;) fits++;
        for (var i = Math.Min(fits, seen.Count) - 1; i >= 0; i--)
        {
            var (light, much, way, far) = seen[i];
            // from afar the fog in between swallows most of it
            much *= 1 - fog + fog * MathF.Max(0.4f, MathF.Exp(-1.5f * MathF.Max(0, far - 500) / town.FogTo));
            if (town.Canals && light.Out != default)
            {
                // In narrow streets one stands right beside the doors: there a beam in the air looked like a spotlight
                much *= Between(far, 1);
                Glow(camera, light with { Size = light.Size * 0.62f }, much * 0.5f, way, far, Discs(far, fine));
                if (far < 3200) Spill(camera, light, much * Math.Clamp((3200 - far) / 1400, 0, 1));
                continue;
            }
            Glow(camera, light, much, way, far, Discs(far, fine));
            // only near its shop: further off, a hill can hide the shop and leave the beam hanging in the air
            var near = Math.Clamp((3200 - far) / 1400, 0, 1);
            if (light.Out != default && near > 0) Beam(camera, time, light, much * near, i);
        }
    }

    /// <summary>Where the lights at the front of Carmina's airship, or of Mac Anu's gondolas, are right now.</summary>
    public readonly List<Vector3> Ships = [];

    /// <summary>Where the lanterns of Mac Anu's gondolas are when nothing rocks them: for the very first picture.</summary>
    internal static readonly Vector3[] Gondolas = [new(-2113, -888, 96), new(2199, -888, 96)];

    // A small lamp and its glow. On a gondola also the lantern itself, on a pole
    private void ShipLights(Town town, Camera camera, float fog, int room)
    {
        foreach (var at in Ships.OrderByDescending(s => Vector3.DistanceSquared(s, camera.Eye)))
        {
            var way = at - camera.Eye;
            var far = way.Length();
            var light = new FogLight(at, new(1, 0.80f, 0.46f), town.Canals ? 330 : 520, default);
            if (far < 60 || (room -= 2 * Needs(light, 1) + 24) < 0 || !camera.Facing(way / far, 0.05f + light.Size / far)) continue;
            var much = fog * MathF.Max(town.Canals ? 0.4f : 0.6f, MathF.Exp(-MathF.Max(0, far - 1500) / (2 * town.FogTo)));
            if (town.Canals)
            {
                var side = Vector3.Normalize(new Vector3(-way.Y, way.X, 0.001f));
                var seen = MathF.Min(1, fog * 3);
                void Box(float wide, float low, float high, Vector3 colour) => Four(At(at + new Vector3(0, 0, low) - side * wide, colour, seen), At(at + new Vector3(0, 0, low) + side * wide, colour, seen), At(at + new Vector3(0, 0, high) + side * wide, colour, seen), At(at + new Vector3(0, 0, high) - side * wide, colour, seen));
                Box(2.5f, -48, -14, new(0.10f, 0.08f, 0.07f)); Box(11, -14, 14, new(1, 0.78f, 0.40f)); Box(13, -17, -13, new(0.12f, 0.10f, 0.08f)); Box(13, 13, 19, new(0.12f, 0.10f, 0.08f));
            }
            Glow(camera, light, much, way, far, 1);
            Glow(camera, light with { Colour = new(1, 0.95f, 0.82f), Size = (town.Canals ? 45 : 80) + far * 0.012f }, town.Canals ? 0.9f * much : MathF.Min(1.3f, 2.2f * much), way, far, 1);
        }
    }

    // Each lit window, or a few next to each other, as a soft spot. The biggest on the screen come first, as there is room for only so many
    private void Windows(short[] windows, float fades, Camera camera, float strong, int room)
    {
        // all of them fit, so none goes out when the player turns
        static int Sides(float far) => far < 3000 ? 8 : 5;
        var seen = new List<(int I, Vector3 At, float Far, float Size, float Strong)>();
        for (var i = 0; i < windows.Length; i += 9)
        {
            Vector3 at = new(windows[i], windows[i + 1], windows[i + 2]), look = new(windows[i + 3] * 0.01f, windows[i + 4] * 0.01f, 0);
            var way = at - camera.Eye;
            var far = way.Length();
            var much = MathF.Min(1, windows[i + 8] / 40f);
            var size = 200 + 190 * MathF.Sqrt(much);
            var facing = look == Vector3.Zero ? 1 : -Vector3.Dot(way, look) / far;
            if (far < 80 || facing < 0.03f || far > fades * 1.6f || !camera.Facing(way / far, 0.03f + size / far)) continue;
            seen.Add((i, at + (look == Vector3.Zero ? way * (-45 / far) : look * 45), far, size, strong * (0.15f + 0.10f * much) * MathF.Min(1, facing * 4) * MathF.Max(0.35f, MathF.Exp(-MathF.Max(0, far - 800) / fades))));
        }
        foreach (var w in seen.OrderByDescending(w => w.Size * w.Strong / w.Far).TakeWhile(w => (room -= Sides(w.Far) * 3) >= 0).OrderByDescending(w => w.Far))
        {
            var sides = Sides(w.Far);
            Vector3 colour = new(windows[w.I + 5] * 0.01f, windows[w.I + 6] * 0.01f, windows[w.I + 7] * 0.01f);
            var hot = At(w.At, Vector3.Lerp(colour, Vector3.One, 0.2f), w.Strong);
            Corner C(int k) { var (sin, cos) = MathF.SinCos(k * MathF.Tau / sides); return At(w.At + (camera.Right * cos + camera.Up * sin) * w.Size, colour * 0.8f, 0); }
            for (var k = 0; k < sides; k++) Corners.AddRange([hot, C(k), C(k + 1)]);
        }
    }

    // The Chaos Gate shines blue at night: a soft light around it, and a pool of it on the ground below. It breathes slowly
    private const int PoolSides = 14, GateCorners = GlowSheets * GlowSides * 21 + PoolSides * 15;
    private static readonly Vector3 GateBlue = new(0.30f, 0.62f, 1);
    private void GateLight(Town town, Camera camera, double time, float night, float fog)
    {
        if (night < 0.02f) return;
        fog = Math.Clamp(fog, 0, 1);
        var at = town.Gate + new Vector3(0, 0, 270);
        var way = at - camera.Eye;
        var far = way.Length();
        var size = 760 + 340 * fog;
        if (far < 40 || far > 16000 || Free - 36 < GateCorners || !camera.Facing(way / far, 0.08f + size / far)) return;
        var much = night * (0.92f + 0.08f * MathF.Sin((float)(time * 1.1 % Math.Tau))) * (1 - fog + fog * MathF.Max(0.35f, MathF.Exp(-MathF.Max(0, far - 500) / 5000)));
        var beat = 1 + 0.04f * MathF.Sin((float)(time * 1.1 % Math.Tau) - 0.8f);
        Corner P(int k, int ring)
        {
            var (sin, cos) = MathF.SinCos(k * MathF.Tau / PoolSides);
            var (r, a) = ring switch { 0 => (0f, 0.46f), 1 => (130f, 0.38f), 2 => (300f, 0.16f), _ => (520f, 0f) };
            return At(town.Gate + new Vector3(cos * r * beat, sin * r * beat, 11 + far * 0.002f), Vector3.Lerp(GateBlue, Vector3.One, 0.25f * a), a * much);
        }
        for (var k = 0; k < PoolSides; k++)
        {
            Corners.AddRange([P(k, 0), P(k, 1), P(k + 1, 1)]);
            Four(P(k, 1), P(k, 2), P(k + 1, 2), P(k + 1, 1));
            Four(P(k, 2), P(k, 3), P(k + 1, 3), P(k + 1, 2));
        }
        Glow(camera, new(at, GateBlue, size, default), much * (0.90f + 0.25f * fog), way, far, Discs(far, true));
    }

    private static int Discs(float far, bool fine) => fine && far < 3500 ? GlowSheets : 1;

    private static int Needs(FogLight light, int sheets) => sheets * GlowSides * (3 + 6 * (GlowRings.Length - 2)) + (light.Out == default ? 0 : Math.Max(Beams * BeamSteps * 12, 6 * 6 * 6));

    // A shop that is only scenery: its doorway is a picture on a flat wall. The light lies right on that wall, a hair towards the eye along the line of sight, and lets the picture show;
    // a sheet standing before it seemed to float. Brightest low in the middle, darker towards the frame
    private void Front(ShopFront front, Camera camera, float much, float far)
    {
        var side = new Vector3(-front.Out.Y, front.Out.X, 0);
        var foot = new Vector3(front.At, 0);
        var near = 0.003f + 3 / far;
        Corner C(int x, int z)
        {
            var bright = (x is 1 or 2 ? 1 : 0.55f) * (z switch { 0 => 0.75f, 1 => 1, _ => 0.45f });
            var on = foot + side * (x switch { 0 => -206, 1 => -90, 2 => 90, _ => 206 }) + Vector3.UnitZ * (z switch { 0 => 4, 1 => 150, _ => 318 });
            return At(on + (camera.Eye - on) * near, front.Colour * new Vector3(1, 0.86f, 0.70f), 0.50f * bright * much);
        }
        for (var x = 0; x < 3; x++) for (var z = 0; z < 2; z++) Four(C(x, z), C(x + 1, z), C(x + 1, z + 1), C(x, z + 1));
    }

    // Some discs one behind the other instead of one, so that a wall which cuts through them doesn't show as a hard line
    private void Glow(Camera camera, FogLight light, float much, Vector3 way, float far, int sheets)
    {
        for (var s = 0; s < sheets; s++)
        {
            var nearer = Math.Min(far * 0.45f, sheets == 1 ? light.Size * 0.3f : light.Size * (0.05f + 0.22f * s));
            var middle = light.At - way * (nearer / far);
            var size = light.Size * (1 - nearer / far) * (1 - 0.13f * s);
            var strong = much * (sheets == 1 ? 0.72f : 0.52f);
            Corner C(int k, int ring)
            {
                var (sin, cos) = MathF.SinCos(k * MathF.Tau / GlowSides);
                var (o, a) = GlowRings[ring];
                return At(middle + (camera.Right * cos + camera.Up * sin) * (size * o), Vector3.Lerp(light.Colour * new Vector3(0.80f, 0.68f, 0.60f), Vector3.Lerp(light.Colour, Vector3.One, 0.35f), a), a * strong);
            }
            for (var k = 0; k < GlowSides; k++)
            {
                Corners.AddRange([C(k, 0), C(k, 1), C(k + 1, 1)]);
                for (var r = 1; r < GlowRings.Length - 1; r++) Four(C(k, r), C(k, r + 1), C(k + 1, r + 1), C(k + 1, r));
            }
        }
    }

    // What falls out of a shop's door into the fog: as wide as the door, wider and fainter outwards, without an edge anywhere
    private void Spill(Camera camera, FogLight light, float much)
    {
        const int steps = 6, across = 6;
        var ahead = Vector3.Normalize(new(light.Out.X, light.Out.Y, -0.20f));
        var from = light.At - new Vector3(light.Out, 0) * 60;
        var side = Vector3.Cross(ahead, Vector3.Normalize(from + ahead * 300 - camera.Eye));
        var seen = side.Length();                                         // looking along it there is nothing to see
        if (seen < 0.05f) return;
        side /= seen;
        Corner C(int step, int edge)
        {
            var (k, e) = (step / (float)steps, 2f * edge / across - 1);
            var soft = (1 - e * e) * (1 - e * e);
            return At(from + ahead * (light.Size * 0.95f * k) + side * (e * (190 + 230 * k)), light.Colour, 0.17f * much * seen * soft * MathF.Min(1, k * 4) * (1 - k) * (1 - k));
        }
        for (var s = 0; s < steps; s++) for (var e = 0; e < across; e++) Four(C(s, e), C(s, e + 1), C(s + 1, e + 1), C(s + 1, e));
    }

    // Each a strip turned to the camera: bright and narrow at the door, wide and gone at its end
    private void Beam(Camera camera, double time, FogLight light, float much, int which)
    {
        for (var b = 0; b < Beams; b++)
        {
            var turn = 0.42f * (b - 1) + 0.05f * MathF.Sin((float)(time * 0.13 % Math.Tau) + 2 * b + which);
            var (sin, cos) = MathF.SinCos(turn);
            var ahead = Vector3.Normalize(new(light.Out.X * cos - light.Out.Y * sin, light.Out.X * sin + light.Out.Y * cos, -0.22f));
            var from = light.At + ahead * 30;
            var side = Vector3.Cross(ahead, from + ahead * 400 - camera.Eye);
            if (side.LengthSquared() < 1) continue;
            side = Vector3.Normalize(side);
            var shine = 0.36f * much * (0.85f + 0.15f * MathF.Sin((float)(time * 0.21 % Math.Tau) + 1.7f * b));
            Corner C(int step, int edge)
            {
                var k = step / (float)BeamSteps;
                return At(from + ahead * (light.Size * 1.25f * k) + side * (edge * (55 + 190 * k)), light.Colour, edge == 0 ? shine * (1 - k) * (1 - 0.35f * k) : 0);
            }
            for (var s = 0; s < BeamSteps; s++) { Four(C(s, -1), C(s, 0), C(s + 1, 0), C(s + 1, -1)); Four(C(s, 0), C(s, 1), C(s + 1, 1), C(s + 1, 0)); }
        }
    }
}
