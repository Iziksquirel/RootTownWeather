using System.Numerics;
using System.Runtime.InteropServices;

namespace RootTownWeather;

/// <summary>A light bulb of the Christmas town: where, red or green.</summary>
public readonly record struct Bulb(Vector3 At, bool Green);

// Mac Anu while its Christmas version is up. Weather of its own: big slow flakes, a blizzard, diamond dust on clear mornings, red and green northern
// lights; at night the strings of lights glow. The snowman and the presents, which had lights here, are gone from the game since December 31, 2026.
public sealed partial class Sky
{
    private const int NightCorners = BlueAcross * BlueUp * 6, LanternCorners = 36 * 8 * 3;

    /// <summary>The bulbs, as the game has them (GameSky.Decorations).</summary>
    public IReadOnlyList<Bulb> Bulbs = [];

    /// <summary>Time as the wind goes: it blows in gusts, but never backwards.</summary>
    private static double Gusty(double time) => time + 1.5 * Math.Sin(time * 0.31) + 0.5 * Math.Sin(time * 0.83 + 1);

    private void Christmas(Town town, Camera camera, double time, Air air)
    {
        var hour = air.Hour;
        var (snow, storm, dust) = (air.Much(Look.Snow), air.Much(Look.Blizzard), air.DiamondDust);
        var covered = Math.Clamp(snow + storm, 0, 1);
        var night = hour.Night;
        var dark = Math.Clamp(night * 1.6f - 0.3f, 0, 1);
        var stars = Math.Clamp(night * 1.8f - 0.8f, 0, 1) * (1 - covered);                       // they stay during the game's own show, whose sky has none

        // The sky and what falls have their room first, and always the same, wherever the player looks: else there were clouds instead of stars as soon as he
        // turned to where many lights are, because they had taken the room. What is left goes to the lights, those that matter most first
        var least = Math.Clamp(covered * 3, 0, 1);
        var starRoom = stars > 0.01f ? (int)((air.Aurora > 0.01f ? 1700 : 2500) - 900 * least) : 0;
        var (meteors, trails) = (air.Much(Look.Meteors), air.Much(Look.Meteors) > 0.019f ? MeteorCorners : 36);
        var sky = starRoom + (stars > 0.01f ? trails : 0) + (night > 0.05f ? NightCorners : 0) + (air.Aurora > 0.01f ? AuroraCorners : 0) + (hour.Gold > 0.01f ? GlowCorners : 0) + (covered > 0.01f ? GreyCorners : 0);
        var falls = storm > 0.01f ? night > 0.05f ? 2200 : 4000 : snow > 0.01f ? night > 0.05f ? 2400 : 4200 : dust > 0.01f ? 1100 : 0;
        _parts.Clear();
        _parts.Add((1, 0, Corners.Count));                                // the clock on the tower, drawn before
        // Lights and windows have their own room, enough for all of them whichever way one looks
        var most = Corners.Count + LightsMost;
        // Draws one part, at most this many corners, and notes down where it belongs, from far to near
        void Part(int place, int atMost, int atLeast, Action<int> draw)
        {
            var (from, room) = (Corners.Count, Math.Min(atMost, most - Corners.Count));
            if (room < atLeast) return;
            draw(room);
            _parts.Add((place, from, Corners.Count - from));
        }
        if (Bright) Part(-1, VeilCorners, VeilCorners, _ => Veil(town, camera));
        if (night > 0.02f) Part(12, GateCorners, GateCorners, _ => GateLight(town, camera, time, night, 0));
        if (night > 0.05f)
        {
            Part(11, 3600, 60, room => Strings(camera, time, dark, 0, covered, room));
            Part(8, LanternCorners, 24, room => Lanterns(camera, time, night, 0, room));
            Part(8, AllLampCorners, LampCorners, room => LampLight(camera, dark, 0, room));
        }
        if (night > 0.05f) Part(6, 9999, 60, room => LitPanes(camera, air, night, Panes.Value, room, 9000));
        // From here on all fits
        _lights = Corners.Count;
        most = GameSkyMost + LightsMost;
        if (night > 0.05f) Part(0, NightCorners, NightCorners, _ => NightSky(town, camera, night * (1 - 0.4f * covered)));
        if (starRoom > 0)
            Part(2, starRoom + trails, 0, _ =>
            {
                Stars(town, camera, time, stars * (1 - 0.25f * air.Aurora), starRoom);
                if (air.OwnSky > 0.01f) Meteors(town, camera, time, air.Turn, meteors, stars * air.OwnSky);
            });
        if (air.Aurora > 0.01f) Part(3, AuroraCorners, AuroraCorners, _ => Aurora(town, camera, time, air.Aurora));
        if (hour.Gold > 0.01f) Part(4, GlowCorners, GlowCorners, _ => Glow(town, camera, hour, 0.7f * (1 - 0.85f * covered)));
        if (covered > 0.01f) Part(5, GreyCorners, GreyCorners, _ => Grey(town, camera, time, covered * 0.9f, air.Lit(new(0.72f, 0.77f, 0.84f), new(0.075f, 0.09f, 0.15f))));
        for (var round = falls > 0 ? Rounds.Length - 1 : -1; round >= 0; round--)
        {
            var r = round;                                                // the far ones first, from room that the lights leave
            Part(14 - r, r == 0 ? falls : 3000, 60, room =>
            {
                if (storm > 0.01f) Blizzard(camera, time, storm, air.Lit(new(0.93f, 0.96f, 1), new(0.60f, 0.66f, 0.82f)), r, room);
                else if (snow > 0.01f) BigFlakes(camera, time, snow, air.Lit(new(1, 1, 1), new(0.60f, 0.66f, 0.84f)), r, room);
                else Dust(camera, time, dust, r, room);
            });
        }

        // far things first
        _drawn.Clear();
        _drawn.AddRange(Corners);
        Corners.Clear();
        _parts.Sort((a, b) => a.Place.CompareTo(b.Place));
        foreach (var (_, from, many) in _parts) Corners.AddRange(CollectionsMarshal.AsSpan(_drawn).Slice(from, many));
    }

    private readonly List<(int Place, int From, int Many)> _parts = [];
    private readonly List<Corner> _drawn = [];

    // The painted sky has bright clouds; at night a dark one goes before them. It ends above the mountains
    private void NightSky(Town town, Camera camera, float much)
    {
        Corner C(int x, int y)
        {
            var u = y / (float)BlueUp;
            var way = Direction((x % BlueAcross) * MathF.Tau / BlueAcross, 0.105f + (MathF.PI / 2 - 0.105f) * MathF.Pow(u, 1.6f));
            var colour = Vector3.Lerp(new(0.060f, 0.080f, 0.165f), new(0.016f, 0.024f, 0.075f), MathF.Pow(u, 0.7f));
            return OnSky(town, camera, way, colour, much * (y == 0 ? 0 : 0.80f), 0.97f);
        }
        for (var y = 0; y < BlueUp; y++)
            for (var x = 0; x < BlueAcross; x++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
    }

    // --- the strings of lights: each bulb with a soft light around it, the biggest on the screen first ---
    private readonly List<(Bulb Bulb, Vector3 Way, float Far, float Size, int I)> _strings = [];

    private void Strings(Camera camera, double time, float night, float thick, float snow, int room)
    {
        night *= GlowMuch;
        if (night <= 0.01f) return;
        _strings.Clear();
        for (var i = 0; i < Bulbs.Count; i++)
        {
            var bulb = Bulbs[i];
            var way = bulb.At - camera.Eye;
            var far = way.Length();
            var size = 125 * (1 + 0.9f * MathF.Min(1, thick) + 0.35f * snow);
            size = MathF.Min(size, far * 0.3f);                             // right before the eye it would fill the picture
            if (far < 60 || far > 14000 || !camera.Facing(way / far, 0.02f + size / far)) continue;
            _strings.Add((bulb, way, far, size, i));
        }
        _strings.Sort((a, b) => (b.Size / b.Far).CompareTo(a.Size / a.Far));
        var many = 0;
        for (; many < _strings.Count; many++) if ((room -= Sides(_strings[many].Far) * 6) < 0) break;
        for (var n = many - 1; n >= 0; n--)
        {
            var (bulb, way, far, size, i) = _strings[n];
            // They take turns in getting a little brighter
            var light = night * (0.86f + 0.14f * MathF.Sin((float)(time * 1.9 % Math.Tau) + 2.1f * i)) * (1 - MathF.Min(1, thick) * (1 - MathF.Max(0.32f, MathF.Exp(-MathF.Max(0, far - 500) / 3200))));
            var hue = bulb.Green ? new Vector3(0.20f, 1, 0.36f) : new Vector3(1, 0.20f, 0.13f);
            var middle = bulb.At - way * (MathF.Min(far * 0.4f, size * 0.8f) / far);
            var sides = Sides(far);
            var heart = MathF.Max(size * 0.17f, far * 0.0026f);               // from afar still about a dot
            Corner C(int k, float r, Vector3 colour, float a) { var (s, c) = MathF.SinCos(k * MathF.Tau / sides); return At(middle + (camera.Right * c + camera.Up * s) * r, colour, a); }
            for (var k = 0; k < sides; k++)
            {
                Corners.AddRange([C(0, 0, hue, 0.50f * light), C(k, size, hue, 0), C(k + 1, size, hue, 0)]);
                Corners.AddRange([C(0, 0, Vector3.Lerp(hue, Vector3.One, 0.65f), 0.95f * light), C(k, heart, hue, 0.12f * light), C(k + 1, heart, hue, 0.12f * light)]);
            }
        }
    }

    private static int Sides(float far) => far < 2600 ? 8 : 5;

    // --- big flakes: slow, no wind, swaying as they come down ---
    private void BigFlakes(Camera camera, double time, float much, Vector3 colour, int round, int room)
    {
        const float box = 1700, tall = 1100;
        var t = (float)(time % 36000);
        var most = Corners.Count + room;
        Everywhere(camera, round, 1500 * much * (round == 0 ? 1 : 0.8f), 75, box, tall, time, (now, i, b, h) =>
        {
            var t = (float)(now % 36000);
            var u = Weather.Unit(Weather.Mix(i, 76));
            return new(48 * MathF.Sin(t * (0.35f + 0.4f * u) + i), 48 * MathF.Cos(t * (0.30f + 0.5f * u) + 2 * i), -(float)(now * (52 + 34 * u) % h));
        }, (i, at, far, seen) =>
        {
            var sides = far < 800 ? 6 : 4;
            if (Corners.Count > most - sides * 3) return;
            var u = Weather.Unit(Weather.Mix(i, 77));
            var size = MathF.Max(4.2f + 4.6f * u * u, far * 0.0036f);
            var light = 0.92f * seen * Math.Clamp((far - 130) / 160, 0, 1);
            if (light < 0.02f) return;
            if (round > 1)                                                // only a dot from there
            {
                var (x, y) = (camera.Right * size, camera.Up * size);
                Four(At(at - x, colour, light * 0.5f), At(at + y, colour, light), At(at + x, colour, light * 0.5f), At(at - y, colour, light));
                return;
            }
            var spin = t * (0.4f + u) + i;
            Corner C(int k, float a) { var (s, c) = MathF.SinCos(spin + k * MathF.Tau / sides); return At(at + (camera.Right * c + camera.Up * s) * (size * 1.7f), colour, a); }
            if (sides == 6) for (var k = 0; k < 6; k++) Corners.AddRange([At(at, colour, light), C(k, 0), C(k + 1, 0)]);   // soft at the rim
            else { var heart = At(at, colour, light); for (var k = 0; k < 4; k++) Corners.AddRange([heart, C(k, 0), C(k + 1, 0)]); }
        });
    }

    // --- blizzard: flakes that fly past in streaks, with the wind ---
    private void Blizzard(Camera camera, double time, float much, Vector3 colour, int round, int room)
    {
        const float box = 1700, tall = 900;
        var most = Corners.Count + room;
        var wind = new Vector3(-0.873f, -0.488f, 0);
        Everywhere(camera, round, 2300 * much * (round == 0 ? 1 : 0.6f), 78, box, tall, time, (now, i, b, h) =>
        {
            var u = Weather.Unit(Weather.Mix(i, 79));
            var run = Gusty(now) * (900 + 500 * u);
            return new((float)(run * wind.X % b), (float)(run * wind.Y % b), -(float)(now * (150 + 130 * u) % h) + 30 * MathF.Sin((float)(now * (1.5 + u) % Math.Tau) + i));
        }, (i, at, far, seen) =>
        {
            if (Corners.Count > most - 12) return;
            var u = Weather.Unit(Weather.Mix(i, 80));
            var way = new Vector3(wind.X, wind.Y, -0.20f + 0.16f * MathF.Sin((float)(time * 1.7 % Math.Tau) + i));
            var side = Vector3.Cross(way, camera.Ahead);
            if (side.LengthSquared() < 0.02f) side = camera.Right;            // coming straight at the eye
            side = Vector3.Normalize(side) * MathF.Max(1.8f + 1.4f * u, far * 0.0030f);
            var light = 0.85f * seen * MathF.Exp(-MathF.Max(0, far - 900) / 3200) * Math.Clamp((far - 190) / 220, 0, 1);
            if (light < 0.02f) return;
            // bright only in the middle and gone at the whole rim, or up close they look like splinters
            var (tail, head) = (At(at - way * (11 + 9 * u), colour, 0), At(at + way * (8 + 5 * u), colour, 0));
            if (round > 0) { Four(tail, At(at + side, colour, light), head, At(at - side, colour, light)); return; }
            var (a, b, heart) = (At(at - side, colour, 0), At(at + side, colour, 0), At(at, colour, light));
            Corners.AddRange([heart, tail, a, heart, a, head, heart, head, b, heart, b, tail]);
        });
    }

    // --- diamond dust: tiny crystals that hang in the cold air and flash when they turn to the low sun ---
    private void Dust(Camera camera, double time, float much, int round, int room)
    {
        const float box = 1300, tall = 700;
        var t = (float)(time % 36000);
        var most = Corners.Count + room;
        bool Flashes(int i) => MathF.Sin(t * (0.9f + 1.5f * Weather.Unit(Weather.Mix(i, 84))) + 7.3f * i) >= 0.86f;   // most are dark at any moment
        Everywhere(camera, round, round switch { 0 => 1300, 1 => 5200, _ => 6400 }, 82, box, tall, time, (now, i, b, h) =>
        {
            var t = (float)(now % 36000);
            var u = Weather.Unit(Weather.Mix(i, 83));
            return new((float)(now * 7 % b) + 14 * MathF.Sin(t * 0.5f + i), 14 * MathF.Cos(t * (0.3f + 0.3f * u) + i), -(float)(now * (9 + 10 * u) % h));
        }, (i, at, far, seen) =>
        {
            if (Corners.Count > most - 12) return;
            var u = Weather.Unit(Weather.Mix(i, 84));
            var flash = MathF.Sin(t * (0.9f + 1.5f * u) + 7.3f * i);
            flash = (flash - 0.86f) / 0.14f;
            var light = much * (round == 0 ? flash * flash : MathF.Min(1, 1.3f * flash)) * seen * Math.Clamp((far - 60) / 60, 0, 1);
            if (light < 0.03f) return;
            var colour = (i % 7) switch { 0 => new Vector3(1, 0.86f, 0.62f), 1 => new(0.72f, 0.90f, 1), 2 => new(1, 0.80f, 0.90f), _ => new(1, 0.99f, 0.95f) };
            var small = MathF.Max(0.9f, far * (round == 0 ? 0.0014f : 0.0017f));
            var big = small * (2.5f + 4 * flash * (0.4f + 0.6f * u));
            // a point with four thin rays
            Corner P(float x, float y, float a) => At(at + camera.Right * x + camera.Up * y, colour, a * light);
            Corners.AddRange([P(-big, 0, 0), P(0, small, 1), P(0, -small, 1), P(big, 0, 0), P(0, -small, 1), P(0, small, 1)]);
            if (round == 2 && i % 3 != 0) return;                         // far off mostly only the long rays can be told
            Corners.AddRange([P(0, big, 0), P(small, 0, 1), P(-small, 0, 1), P(0, -big, 0), P(-small, 0, 1), P(small, 0, 1)]);
        }, Flashes);
    }
}
