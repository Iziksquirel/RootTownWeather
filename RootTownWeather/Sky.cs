using System.Numerics;

namespace RootTownWeather;

/// <summary>The doorway of a shop that is lit at night: the middle of its foot, the way it looks, its light, and whether it is only scenery (the real shops have lamps of their own, so theirs shows from afar).</summary>
public readonly record struct ShopFront(Vector2 At, Vector2 Out, Vector3 Colour, bool Scenery);

/// <summary>A light that makes the fog around it glow at night: where, what colour, how far, and for a shop the way out of its door, along which beams fall.</summary>
public readonly record struct FogLight(Vector3 At, Vector3 Colour, float Size, Vector2 Out);

/// <summary>What a root town's sky and air are like. The sky is a dome around Middle; things have to hang inside it to be seen.</summary>
public sealed record Town(int Number, string Name, Vector2 Middle, float Wide, float High, float Foot, float Low, Vector3 FogColour, float FogFrom, float FogTo, float FogTop, (float Middle, float Half)[] Open)
{
    /// <summary>The weather there and how many of 20 turns each has; null = Carmina's.</summary>
    public (Look Look, int Many)[]? Turns;
    /// <summary>Whether it has day and night; then also what it looks like at night, its lamps, and what the sun's colour is like (green and blue for 1 of red).</summary>
    public bool Cycle;
    public NightLook? Night;
    /// <summary>Where the town's own colours are those of a sunset: what they are multiplied with by day and at dusk.</summary>
    public NightLook? ByDay, AtDusk;
    public Lamp[] Lamps = [];
    public FogLight[] FogLights = [];
    public ShopFront[] Fronts = [];
    /// <summary>How much the shops' light glows into the air on a clear night (in fog: 1).</summary>
    public float ClearGlow;
    /// <summary>The front of the airship or of a gondola, from the middle of its model: a light hangs there in fog.</summary>
    public Vector3? ShipLight;
    /// <summary>Lit windows that glow into the fog.</summary>
    public short[] Windows = [];
    public Vector2 SunColour;
    /// <summary>Directions, from +x towards +y: where the sun goes down, the middle of the aurora, of the rainbow.</summary>
    public float SunSide;
    public float? AuroraSide, RainbowSide;
    /// <summary>Just above the clouds that lie below the town.</summary>
    public float CloudSea;
    /// <summary>Mac Anu: water in the streets, lights in the windows, a clock tower (MacAnu.cs).</summary>
    public bool Canals;
    /// <summary>Where New Year's fireworks are, seen from the town's middle: the direction of the middle of them (Fireworks.cs). Null = the town has none.</summary>
    public float? Fires;
    /// <summary>How far they reach to each side of that, and how much higher than elsewhere they are, where houses hide the lower sky.</summary>
    public float FiresWide = 0.68f, FiresUp;

    /// <summary>Mac Anu while its Christmas version is up: a winter sky and strings of lights (Christmas.cs).</summary>
    public bool Festive;
    /// <summary>Lia Fail: always night, a giant glowing rock over the plaza (LiaFail.cs).</summary>
    public bool Relic;
    /// <summary>Net Slum: always night, in the middle of an empty sky (NetSlum.cs).</summary>
    public bool Slum;
    /// <summary>The spot on the ground over which the Chaos Gate hangs.</summary>
    public Vector3 Gate;
    /// <summary>What the settings and the weather's dice know the town by: the Christmas town has its own.</summary>
    public int Key => Festive ? Number + 10 : Number;

    /// <summary>Whether a look is one of this town's.</summary>
    public bool Can(Look look) => look switch
    {
        Look.Fog or Look.CloudBank => false,                              // no fog any more
        _ when Relic || Slum => Relic && look == Look.Storm || Fires != null && look is Look.Fireworks or Look.Finale || Array.Exists(Turns!, t => t.Look == look),
        Look.BigShower => !Festive,
        Look.Meteors => true,
        Look.MilkyWay => Weather.Over(this) || Weather.Under(this),
        Look.Fireworks or Look.Finale => Fires != null,
        Look.Fireflies or Look.BlueFireflies or Look.PinkFireflies or Look.RainbowFireflies => Weather.Under(this),
        Look.Storm => Weather.Over(this) || Weather.Under(this),
        Look.DiamondDust => Festive,
        Look.Aurora => AuroraSide != null,
        Look.Rainbow or Look.DoubleRainbow => RainbowSide != null,
        _ => Turns == null ? look is <= Look.RedMoon or Look.BlueMoon or Look.NightClouds : Array.Exists(Turns, t => t.Look == look),
    };

    /// <summary>A direction where the houses leave room: which of the open sides, where in it, how high (0 to 1 each).</summary>
    public Vector3 InTheOpen(int side, float across, float up)
    {
        var (middle, half) = Open[side % Open.Length];
        var (sin, cos) = MathF.SinCos(middle + half * (2 * across - 1));
        var (high, flat) = MathF.SinCos(0.68f + 0.22f * up);
        return new(cos * flat, sin * flat, high);
    }

    /// <summary>Whether houses painted on a ring stand before the sky's foot (Carmina): what hangs low has to be behind them.</summary>
    public bool Skyline;

    /// <summary>
    /// The town's own sky stands still around the town's middle. So everything in the sky has its place as seen from there, and this gives the way
    /// to it from the camera: otherwise the added stars would slide over the painted ones as the player walks.
    /// </summary>
    public Vector3 Pin(Vector3 eye, Vector3 way)
    {
        Vector3 hub = new(Middle, 300);
        return Vector3.Normalize(hub + way * (1.015f * ToSky(hub, way)) - eye);
    }

    /// <summary>How far in front of the sky something hangs: depth, or behind the ring of houses where that is.</summary>
    public float Behind(Vector3 way, float depth) => Skyline && way.Z < 0.16f ? 1 : depth;

    /// <summary>How far the sky is that way.</summary>
    public float ToSky(Vector3 eye, Vector3 way)
    {
        if (Festive) return ToWinterSky(eye, way);
        var (e, w) = (new Vector3((eye.X - Middle.X) / Wide, (eye.Y - Middle.Y) / Wide, (eye.Z - Foot) / High), new Vector3(way.X / Wide, way.Y / Wide, way.Z / High));
        var (a, b, c) = (w.LengthSquared(), Vector3.Dot(e, w), e.LengthSquared() - 1);
        return (-b + MathF.Sqrt(MathF.Max(0, b * b - a * c))) / a;
    }

    // Two thin layers of cloud hang inside the winter sky, the lower one like a flat tent: about 18,000 wide at the ground, 7,520 high in the middle.
    // Things have to be inside it, and behind the ring of mountains, which is 15,076 out and 1,600 high.
    private static float ToWinterSky(Vector3 e, Vector3 w)
    {
        const float top = 8150, steep = 0.416f, cap = 7250, most = 18200;
        var far = most / MathF.Max(0.2f, w.Length());
        if (w.Z > 1e-4f) far = MathF.Min(far, (cap - e.Z) / w.Z);
        // (top - z)^2 = (steep r)^2 along the way
        var h = top - e.Z;
        var k = steep * steep;
        var (a, b, c) = (w.Z * w.Z - k * (w.X * w.X + w.Y * w.Y), -h * w.Z - k * (e.X * w.X + e.Y * w.Y), h * h - k * (e.X * e.X + e.Y * e.Y));
        if (MathF.Abs(a) < 1e-6f) return MathF.Max(500, far);
        var d = b * b - a * c;
        if (d < 0) return MathF.Max(500, far);
        d = MathF.Sqrt(d);
        foreach (var t in (ReadOnlySpan<float>)[(-b - d) / a, (-b + d) / a]) if (t > 0 && t < far) far = t;
        return MathF.Max(500, far);
    }
}

/// <summary>Builds the see-through triangles of the weather: stars, moon, meteors, constellations and fog, the farthest first.</summary>
public sealed partial class Sky
{
    public readonly List<Corner> Corners = new(GameSkyMost + LightsMost);
    // The sky, the fog and what falls share this many. Windows and lamps have twice as many, all their own: with one room for all, windows went dark as soon as the player turned to the
    // snowman's lights. _lights = how many of those are in Corners already
    private const int GameSkyMost = 8190, LightsMost = 2 * GameSkyMost;
    private int _lights;
    private int Free => GameSkyMost + _lights - Corners.Count;
    /// <summary>Draws lights into their own room; it gets how many corners fit.</summary>
    private void Lights(Action<int> draw)
    {
        var from = Corners.Count;
        draw(LightsMost - _lights);
        _lights += Corners.Count - from;
    }
    // How many corners each part may take. Together they stay under what fits.
    public const int FogCorners = Sheets * Across * Down * 6, MoonGlow = 4 * MoonSides * 6, MeteorCorners = Streams * 36, SignCorners = 900;
    private const int Sheets = 22, Across = 8, Down = 5, MoonSides = 36, Streams = 20, BigStreams = 150, BigCorners = 50 * 36;

    // The player's own choice of how heavy it all looks (Plugin.cs). It never changes which weather there is, or when
    /// <summary>How much comes down of what falls or drifts through the air, how bright lamps and windows are, and how bright lightning is: 1 = all of it, 0 = none.</summary>
    public float FallMuch = 1, GlowMuch = 1, FlashMuch = 1;

    /// <summary>Whether the sky is bright enough to shine over dark houses next to it with Inkwell's soft glow on. Nothing that is hung then is a source of glow.</summary>
    public bool Bright;

    // Marks the town's own sky for that: a dome before it, one part in 128 thick, so it can't be seen. What is marked is the last thing drawn at a place, however thin
    private const int VeilAcross = 24, VeilUp = 6, VeilCorners = VeilAcross * VeilUp * 6;
    private void Veil(Town town, Camera camera)
    {
        Corner C(int x, int y) => OnSky(town, camera, Direction((x % VeilAcross) * MathF.Tau / VeilAcross, -0.10f + (MathF.PI / 2 + 0.10f) * y / VeilUp), new(0.70f, 0.75f, 0.82f), 1 / 128f, 0.97f);
        for (var y = 0; y < VeilUp; y++)
            for (var x = 0; x < VeilAcross; x++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
    }

    /// <summary>Draws the sky at a time.</summary>
    public void Draw(Town town, Camera camera, double time, Air air, bool signs, double? signSince = null)
    {
        Corners.Clear();
        _lights = 0;
        _ownSky = air.OwnSky;
        Bright = (town.Cycle || town.Festive) && air.Hour.Night < 0.9f;     // the red of dusk is bright until then
        if (town.Canals) Clock(camera, time, air);                        // first, so that fog goes before it
        if (town.Canals) Lights(_ => PolesInWater(town, camera, time, air));
        if (town.Relic) Relic(town, camera, time, air); else if (town.Slum) SlumSky(town, camera, time, air); else
        if (town.Festive) Christmas(town, camera, time, air);
        else if (town.Cycle)
        {
            if (Bright) Lights(_ => Veil(town, camera));
            Open(town, camera, time, air);
        }
        else Night(town, camera, time, air, signs, signSince);
        // Over the limit nothing at all would be drawn. The parts leave each other room, so this is only for the odd moment between two weathers
        if (Corners.Count > GameSkyMost + LightsMost) Corners.RemoveRange(GameSkyMost + LightsMost, Corners.Count - GameSkyMost - LightsMost);
    }

    private void Night(Town town, Camera camera, double time, Air air, bool signs, double? signSince)
    {
        float Much(Look look) => air.Much(look);
        var turn = air.Turn;
        var fog = Much(Look.Fog);
        var clear = 1 - fog;
        var meteors = Much(Look.Meteors);
        var big = Much(Look.BigShower);
        var (huge, red, blue) = (Much(Look.HugeMoon), Much(Look.RedMoon), Much(Look.BlueMoon));
        // While one moon fades into the other weather it stays where it was
        var moon = huge + red + blue;
        if (fog > 0 && moon > 0)                                          // there is no room for both: one goes, then the other comes
        {
            var part = Math.Clamp(moon * 2 - 1, 0, 1) / moon;
            (huge, red, blue, moon, fog) = (huge * part, red * part, blue * part, moon * part, Math.Clamp(fog * 2 - 1, 0, 1));
            clear = 1 - fog;
        }
        // the same with clouds: they have a moon of their own, small and white
        var clouds = Much(Look.NightClouds);
        if (clouds > 0 && moon > 0)
        {
            var part = Math.Clamp(moon * 2 - 1, 0, 1) / moon;
            (huge, red, blue, moon, clouds) = (huge * part, red * part, blue * part, moon * part, Math.Clamp(clouds * 2 - 1, 0, 1));
        }
        var rest = GameSkyMost - OverheadCorners - (fog > 0 ? NightSheets * Across * Down * 6 + SkylineCorners + FogLightCorners + 1000 : SignCorners) - (meteors > 0.019f ? MeteorCorners : 36) - (big > 0 ? BigCorners : 0) - GateCorners;
        Overhead(town, camera, 1 - 0.3f * red);
        // The brighter the moon, the fewer faint stars. In fog only some, and dim
        Stars(town, camera, time, clear * (1 - 0.35f * moon) + 0.55f * fog, rest);
        var moonTurn = air.Now is Look.HugeMoon or Look.RedMoon or Look.BlueMoon ? turn : turn - 1;
        if (moon > 0) Lights(_ => Moon(town, camera, moonTurn, huge, red, blue));      // in the lights' room, so that there are still stars
        var cloudTurn = air.Now == Look.NightClouds ? turn : turn - 1;
        if (clouds > 0) Lights(_ => Moon(town, camera, cloudTurn, 0, 0, 0, clouds));
        if (clear > 0.01f) Meteors(town, camera, time, turn, meteors, clear);
        if (big > 0.01f) BigShower(town, camera, time, air, big, clear);
        if (air.Now == Look.Fireworks || air.Was == Look.Fireworks) Lights(room => Fireworks(town, camera, time, air, room));
        clear *= 1 - Much(Look.Fireworks);                                           // no constellations among them
        if (signs && fog <= 0 && clear > 0.01f)
        {
            var sign = signSince is { } since && time - since is >= 0 and < Weather.Shown and var age ? Ahead(since, (float)age) : Weather.Sign(time);
            if (sign is { } s) Sign(town, camera, s.Sign, s.Age, s.Place, moon > 0 ? 1 - MoonSide(moonTurn) : clouds > 0 ? 1 - MoonSide(cloudTurn) : (int)(s.Place % 2), clear);
        }
        if (clouds > 0.003f) Lights(_ => NightClouds(town, camera, time, clouds, MoonWay(town, cloudTurn), clouds));
        if (fog <= 0.003f) GateLight(town, camera, time, 1.3f, 0);
        else
        {
            // Carmina is dark by itself: a black fog as in Dun Loireag swallowed its streets and the city behind them. This one is thin, and blue like the night
            Fog(camera, time, fog, CarminaFog, town.FogFrom, town.FogTo, town.FogTop, camera.Eye.Z - 200, 1, NightSheets, thin: 0.52f);
            SkylineGlow(camera, fog);
            Lights(room => Windows(town.Windows, town.FogTo, camera, fog, room));
            air.Dark = 1;
            GateLight(town, camera, time, 1.2f, fog);
            FogLights(town, camera, time, air, fog, Free);
            ShipLights(town, camera, fog, Free);
        }
    }

    // Carmina's own sky ends in plain black high up. A deep blue goes before it there, so that looking up is still looking at the night
    private const int OverheadAcross = 16, OverheadUp = 4, OverheadCorners = OverheadAcross * OverheadUp * 6, NightSheets = 12, SkylineCorners = 24 * 12;
    private static readonly Vector3 CarminaFog = new(0.105f, 0.130f, 0.225f);
    private void Overhead(Town town, Camera camera, float much)
    {
        ReadOnlySpan<float> ups = [0.17f, 0.38f, 0.70f, 1.10f, MathF.PI / 2], thick = [0, 0.48f, 0.75f, 0.85f, 0.85f];
        var (up, a) = (ups.ToArray(), thick.ToArray());
        Corner C(int x, int y) => OnSky(town, camera, Direction((x % OverheadAcross) * MathF.Tau / OverheadAcross, up[y]), Vector3.Lerp(new(0.070f, 0.095f, 0.200f), new(0.050f, 0.068f, 0.155f), y / 4f), much * a[y], 0.96f);
        for (var y = 0; y < OverheadUp; y++)
            for (var x = 0; x < OverheadAcross; x++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
    }

    // The windows of the city on the horizon, too small to glow one by one: together they light the fog over it, more here and less there.
    // The city is a ring of flat walls around (-80, 2392). The glow has the same corners a little further in: as a plain circle (0.7.6 to 0.7.8) it went through the walls, and whole blocks of the city lost it
    private static readonly Vector2[] Skyline = [new(-20704, -3296), new(-18576, -8600), new(-15176, -13160), new(-10760, -16656), new(-5768, -18856), new(-80, -19600), new(5608, -18856), new(10592, -16656), new(15016, -13160), new(18416, -8600), new(20544, -3296), new(21272, 2392), new(21800, 8080), new(20680, 13392), new(18952, 17944), new(13784, 21440), new(7096, 23640), new(-80, 24392), new(-7256, 23640), new(-13944, 21440), new(-19112, 17944), new(-20840, 13392), new(-21968, 8080), new(-21432, 2392)];
    private void SkylineGlow(Camera camera, float fog)
    {
        static Vector2 Wall(int i) => new Vector2(-80, 2392) + (Skyline[i % Skyline.Length] - new Vector2(-80, 2392)) * 0.985f;
        Corner C(int x, int y)
        {
            x %= Skyline.Length;
            var some = 0.75f + 0.5f * MathF.Sin(x * 2.4f) * MathF.Sin(x * 0.9f + 1);
            return At(new Vector3(Wall(x), y switch { 0 => 0, 1 => 620, _ => 2300 }), new(1, 0.72f, 0.38f), fog * (y switch { 0 => 0.10f, 1 => 0.17f, _ => 0 }) * some);
        }
        for (var x = 0; x < Skyline.Length; x++)
        {
            var way = new Vector3((Wall(x) + Wall(x + 1)) / 2, 600) - camera.Eye;
            if (camera.Facing(Vector3.Normalize(way), 0.16f)) for (var y = 0; y < 2; y++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
        }
    }

    // One that was asked for in the settings: the next in line each time
    private static (int Sign, float Age, ulong Place)? Ahead(double since, float age) => ((int)((long)(since / 7) % Weather.Signs), age, Weather.Mix((long)since, 6));

    /// <summary>How long the game's step up to this picture is, in seconds. The game shows several pictures for each of its steps, so what moves also says how far it came in this one.</summary>
    public double Step = 1 / 30.0;

    /// <summary>Notes down for all corners from this one on that they have moved together.</summary>
    private void Moved(int from, Vector3 by)
    {
        foreach (ref var c in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Corners)[from..]) c = c with { DX = c.DX + by.X, DY = c.DY + by.Y, DZ = c.DZ + by.Z };
    }

    private static Corner At(Vector3 at, Vector3 colour, float alpha)
    {
        static uint B(float v, float most) => (uint)Math.Clamp(v * most + 0.5f, 0, most);
        return new(at.X, at.Y, at.Z, B(colour.X, 255) | B(colour.Y, 255) << 8 | B(colour.Z, 255) << 16 | B(alpha, 128) << 24);
    }

    private static (Vector3 Right, Vector3 Up) Frame(Vector3 way)
    {
        var right = Vector3.Normalize(Vector3.Cross(way, MathF.Abs(way.Z) > 0.999f ? Vector3.UnitX : Vector3.UnitZ));
        return (right, Vector3.Cross(right, way));
    }

    private static Vector3 Direction(float around, float up)
    {
        var (sin, cos) = MathF.SinCos(around);
        var (high, flat) = MathF.SinCos(up);
        return new(cos * flat, sin * flat, high);
    }

    // --- the stars ---
    private readonly record struct Star(Vector3 Way, float Size, float Light, Vector3 Colour, float Speed, float Start);
    private static readonly Star[] AllStars = Make();

    private void Stars(Town town, Camera camera, double time, float light, int room)
    {
        // Always the same stars, in whatever direction the player looks: as many as fit where most of them are in view
        var many = StarsFor(camera, room);
        room += Corners.Count - 12;
        for (var i = 0; i < many; i++)
        {
            var s = AllStars[i];
            var bright = Math.Clamp(light * 1.6f - s.Start, 0, 1) * s.Light;   // the bright ones come first
            if (bright <= 0 || s.Way.Z < town.Low) continue;
            var way = town.Pin(camera.Eye, s.Way);
            // The game's own fireworks in Mac Anu come along with the camera, so the stars do as well for as long, or the fireworks would slide over them as the player walks
            if (_ownSky < 1) way = Vector3.Normalize(Vector3.Lerp(s.Way, way, _ownSky));
            if (!camera.Facing(way)) continue;
            if (Corners.Count > room) break;                              // the faintest are last
            bright *= 1 + (s.Size > 34 ? 0.22f : 0.12f) * (float)Math.Sin(time * s.Speed % Math.Tau + s.Start * 40);
            Dot(town, camera, way, s.Size, s.Colour, bright, town.Behind(way, 0.94f));
        }
    }

    private int[] _starRoom = [];                                         // for the first n stars: the most corners that any view of the sky takes
    private (float, float) _starView;

    private int StarsFor(Camera camera, int room)
    {
        var view = (MathF.Round(camera.Wide, 1), MathF.Round(camera.High, 1));
        if (view != _starView || _starRoom.Length == 0)
        {
            _starView = view;
            _starRoom = new int[AllStars.Length];
            for (var a = 0; a < 24; a++)
                for (var p = 0; p < 6; p++)
                {
                    var ahead = Direction(a * MathF.Tau / 24, p * 0.26f);
                    var right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitZ));
                    var c = camera with { Ahead = ahead, Right = right, Up = Vector3.Cross(right, ahead) };
                    var n = 0;
                    for (var i = 0; i < AllStars.Length; i++)
                    {
                        var s = AllStars[i];
                        if (s.Way.Z > 0 && c.Facing(s.Way)) n += s.Size > 34 ? 12 : s.Size < 27 ? 3 : 6;
                        _starRoom[i] = Math.Max(_starRoom[i], n);
                    }
                }
        }
        var at = Array.BinarySearch(_starRoom, (int)(room * 0.94f));
        if (at < 0) at = ~at;
        return Math.Min(at, AllStars.Length);
    }

    private void Dot(Town town, Camera camera, Vector3 way, float wide, Vector3 colour, float light, float depth)
    {
        var far = depth * town.ToSky(camera.Eye, way);
        var middle = camera.Eye + way * far;
        var (right, up) = Frame(way);
        var size = (wide > 34 ? wide : wide * 1.2f) * far / 20000;
        Corner C(float x, float y, float a) => At(middle + (right * x + up * y) * size, colour, a);
        if (wide > 34)                                                    // bright: a point that fades to its rim
            for (var i = 0; i < 4; i++)
            {
                var (x, y) = i switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };
                Corners.AddRange([C(0, 0, light), C(x * 1.7f, y * 1.7f, 0), C(-y * 1.7f, x * 1.7f, 0)]);
            }
        else if (wide < 27) Corners.AddRange([C(-0.95f, -0.6f, light), C(0.95f, -0.6f, light), C(0, 1.1f, light)]);    // about a dot on the screen
        else Corners.AddRange([C(-1, 0, light), C(0, 1, light), C(1, 0, light), C(-1, 0, light), C(1, 0, light), C(0, -1, light)]);
    }

    private static Star[] Make()
    {
        ulong n = 0;
        float R(float a, float b) => a + (b - a) * Weather.Unit(Weather.Mix((long)n++, 11));
        var pole = Vector3.Normalize(new(-0.42f, 0.55f, 0.60f));         // of the band where they are closest together
        var stars = new List<Star>();
        while (stars.Count < 5200)
        {
            var z = R(-0.25f, 1);
            var (sin, cos) = MathF.SinCos(R(0, MathF.Tau));
            var way = new Vector3(cos * MathF.Sqrt(1 - z * z), sin * MathF.Sqrt(1 - z * z), z);
            var off = Vector3.Dot(way, pole);
            var band = MathF.Exp(-off * off / 0.03f);
            if (R(0, 1) > 0.32f + 0.68f * band) continue;
            var (bright, plain) = (stars.Count < 260, stars.Count < 1600);
            var colour = (int)R(0, 7) switch { 0 or 1 => new Vector3(0.72f, 0.84f, 1), 2 => new(1, 0.88f, 0.72f), 3 => new(0.86f, 0.80f, 1), _ => new(0.95f, 0.97f, 1) };
            stars.Add(new(way, bright ? 35 + 30 * MathF.Pow(R(0, 1), 1.6f) : plain ? R(27, 33) : R(19, 26.9f), bright ? R(0.8f, 1) : plain ? R(0.5f, 0.95f) : R(0.42f, 0.85f), colour, R(1.2f, 4.5f), bright ? R(0, 0.3f) : R(0.1f, 0.6f)));
        }
        return [.. stars];
    }

    // --- the moon ---
    private static int MoonSide(long turn) => (int)(Weather.Mix(turn, 23) % 2);

    private static Vector3 MoonWay(Town town, long turn) => town.InTheOpen(MoonSide(turn), Weather.Unit(Weather.Mix(turn, 21)), Weather.Unit(Weather.Mix(turn, 22)));
    private void Moon(Town town, Camera camera, long turn, float huge, float red, float blue, float small = 0)
    {
        var way = town.Pin(camera.Eye, MoonWay(town, turn));
        var light = huge + red + blue + small;
        var wide = (huge * 0.185f + red * 0.125f + blue * 0.150f + small * 0.055f) / light;                // the real one is 0.0045
        if (!camera.Facing(way, wide * 2.6f)) return;
        var (right, up) = Frame(way);
        var (warm, cold) = (red / light, blue / light);
        var glow = Vector3.Lerp(new(0.62f, 0.74f, 1), new(1, 0.22f, 0.10f), warm);
        glow = Vector3.Lerp(glow, new(0.12f, 0.42f, 1), cold);
        Corner P(float r, int side, Vector3 colour, float alpha, float depth)
        {
            var (sin, cos) = MathF.SinCos(side % MoonSides * MathF.Tau / MoonSides);
            var to = Vector3.Normalize(way + (right * cos + up * sin) * (r * wide));
            return At(camera.Eye + to * (depth * town.ToSky(camera.Eye, to)), colour, alpha);
        }
        // the light around it
        ReadOnlySpan<float> rings = [0.96f, 1.12f, 1.45f, 1.95f, 2.6f], lights = [0.42f, 0.22f, 0.10f, 0.035f, 0];
        for (var i = 0; i < 4; i++)
            for (var k = 0; k < MoonSides; k++)
            {
                Corner a = P(rings[i], k, glow, light * lights[i], 0.93f), b = P(rings[i + 1], k, glow, light * lights[i + 1], 0.93f), c = P(rings[i + 1], k + 1, glow, light * lights[i + 1], 0.93f), d = P(rings[i], k + 1, glow, light * lights[i], 0.93f);
                Corners.AddRange([a, b, c, a, c, d]);
            }
        // its face
        for (var i = 0; i < MoonFace.Length; i += 4)
        {
            var to = Vector3.Normalize(way + (right * (MoonFace[i] * 0.0001f) + up * (MoonFace[i + 1] * 0.0001f)) * wide);
            var shade = MoonFace[i + 2] * 0.001f;
            var colour = Vector3.Lerp(new Vector3(0.93f, 0.95f, 1) * shade, new Vector3(0.90f, 0.26f, 0.13f) * (shade * shade * 1.05f), warm);
            colour = Vector3.Lerp(colour, new Vector3(0.30f, 0.60f, 1.05f) * (0.25f + 0.80f * shade * shade), cold);
            Corners.Add(At(camera.Eye + to * (0.925f * town.ToSky(camera.Eye, to)), colour, light * MoonFace[i + 3] * 0.001f));
        }
    }

    // --- meteors ---
    // Each stream has one after the other, at times worked out from the clock. In a shower all of them run and come from one point of the sky;
    // on a clear night only a single one falls now and then.
    private void Meteors(Town town, Camera camera, double time, long turn, float shower, float clear)
    {
        var source = Direction(Weather.Unit(Weather.Mix(turn, 31)) * MathF.Tau, 0.95f);
        for (var stream = 0; stream < Streams; stream++)
        {
            var rare = shower < 0.02f;
            if (rare && stream > 0) return;
            var every = rare ? 24.0 : 2.6 + 0.37 * stream;
            var count = (long)Math.Floor(time / every);
            float U(int k) => Weather.Unit(Weather.Mix(count * Streams + stream, 40 + k));
            if (U(0) < 0.18f || !rare && U(1) > shower) continue;        // a shower begins and ends with a few
            var fire = U(2) > 0.93f;                                     // a fireball
            var length = (fire ? 1.5f : 0.55f) + 0.5f * U(3);
            var t = (float)((time - count * every - (every - length) * U(4)) / length);
            if (t is <= 0 or >= 1) continue;
            // half of them over the sides that the houses leave open, or a street would hardly see any
            var from = Direction(U(10) < 0.5f ? town.Open[(int)(U(11) * town.Open.Length)].Middle + 1.2f * (U(5) - 0.5f) : U(5) * MathF.Tau, 0.40f + 0.70f * U(6));
            var away = rare ? Direction(U(7) * MathF.Tau, -0.5f) : from - source * Vector3.Dot(from, source) / 1;
            away -= from * Vector3.Dot(away, from);
            if (!rare) away = from * Vector3.Dot(from, source) - source;  // straight away from the source, along the sky
            if (away.LengthSquared() < 0.02f) continue;
            var run = Vector3.Normalize(away) * ((fire ? 0.55f : 0.30f) + 0.25f * U(8));
            // over Fort Ouph, and so over Dun Loireag below it, some are blue
            var blue = !rare && !fire && (Weather.Over(town) || Weather.Under(town)) && U(12) < 0.35f;
            Streak(town, camera, from, blue ? run * 1.3f : run, t, (float)(Step / length), blue ? clear : clear * (0.65f + 0.35f * U(9)), fire, blue ? new(0.10f, 0.42f, 1) : null, blue ? 1.35f : 1);
        }
    }

    // The rare one: dozens a second over the whole sky, all from one place, in waves that swell and thin out
    private void BigShower(Town town, Camera camera, double time, Air air, float much, float clear)
    {
        var turn = air.Now == Look.BigShower ? air.Turn : air.Turn - 1;
        var source = Direction(Weather.Unit(Weather.Mix(turn, 82)) * MathF.Tau, 1.05f);
        var most = Corners.Count + BigCorners - 36;
        var wave = 0.72f + 0.28f * MathF.Sin((float)(time / 19 % 1 * Math.Tau)) * MathF.Sin((float)(time / 47 % 1 * Math.Tau));
        for (var stream = 0; stream < BigStreams && Corners.Count <= most; stream++)
        {
            var every = 1.9 + 0.009 * stream;
            var count = (long)Math.Floor(time / every);
            float U(int k) => Weather.Unit(Weather.Mix(count * BigStreams + stream, 400 + k));
            if (U(0) > much * wave) continue;                            // it begins and ends with a few
            var fire = U(1) > 0.92f;
            var length = (fire ? 1.5f : 0.6f) + 0.5f * U(2);
            var t = (float)((time - count * every - (every - length) * U(3)) / length);
            if (t is <= 0 or >= 1) continue;
            var from = Direction(U(4) < 0.4f ? town.Open[(int)(U(5) * town.Open.Length)].Middle + 1.3f * (U(6) - 0.5f) : U(6) * MathF.Tau, 0.22f + 0.95f * U(7));
            var away = from * Vector3.Dot(from, source) - source;         // straight away from the source, along the sky
            if (away.LengthSquared() < 0.02f) continue;
            Streak(town, camera, from, Vector3.Normalize(away) * ((fire ? 0.70f : 0.34f) + 0.36f * U(8) * U(8)), t, (float)(Step / length), clear * (0.60f + 0.50f * U(9)), fire);
        }
    }

    private void Streak(Town town, Camera camera, Vector3 from, Vector3 run, float t, float step, float strength, bool fire, Vector3? tint = null, float broad = 1)
    {
        const int steps = 6;
        var light = strength * MathF.Min(1, MathF.Min(t / 0.15f, (1 - t) / 0.45f));
        Vector3 Way(float v) => town.Pin(camera.Eye, Vector3.Normalize(from + run * v));
        if (Vector3.Normalize(from + run * t).Z < town.Low || !camera.Facing(Way(t), 0.4f)) return;
        var side = Vector3.Normalize(Vector3.Cross(from, run));
        var (head, tail) = (t, MathF.Max(0, t - 0.7f));
        Vector3 cold = fire ? new(0.45f, 1, 0.72f) : tint ?? new(0.6f, 0.78f, 1), hot = fire ? new(1, 0.96f, 0.80f) : tint is { } own ? Vector3.Lerp(Vector3.One, own, 0.5f) : Vector3.One;
        Corner C(int i, float wide)                                       // widest and brightest at its head
        {
            var k = i / (float)steps;
            Vector3 On(float v)
            {
                var way = Way(v);
                return camera.Eye + (way + side * (wide * (fire ? 2.4f : broad) * (0.0004f + 0.0022f * k))) * (town.Behind(way, 0.90f) * town.ToSky(camera.Eye, way));
            }
            var (at, was) = (On(tail + (head - tail) * k), On(MathF.Max(0, tail - step) + (head - step - MathF.Max(0, tail - step)) * k));
            return At(at, Vector3.Lerp(cold, hot, k * k), light * k * k) with { DX = at.X - was.X, DY = at.Y - was.Y, DZ = at.Z - was.Z };
        }
        for (var i = 0; i < steps; i++) Corners.AddRange([C(i, -1), C(i, 1), C(i + 1, 1), C(i, -1), C(i + 1, 1), C(i + 1, -1)]);
    }

    // --- constellations: the game's six element symbols. The other shapes are only for the fireworks ---
    /// <summary>A symbol's stars, and which of them are joined, in the order in which the lines are drawn. x to the right and y up, from -1 to 1.</summary>
    public readonly record struct Shape(string Name, Vector3 Colour, Vector2[] Stars, (int A, int B)[] Lines);

    public static readonly Shape[] Shapes = MakeShapes();

    private void Sign(Town town, Camera camera, int which, float age, ulong place, int open, float clear)
    {
        var shape = Shapes[which];
        var way = town.Pin(camera.Eye, town.InTheOpen(open, Weather.Unit(place), Weather.Unit(Weather.Mix((long)place, 7))));
        const float size = 0.205f;
        if (!camera.Facing(way, size)) return;
        var (right, up) = Frame(way);
        var gone = Math.Clamp(((float)Weather.Shown - age) / 9, 0, 1) * clear;    // it fades back into the other stars
        Vector3 Way(Vector2 p) => Vector3.Normalize(way + (right * p.X + up * p.Y) * size);
        // first the stars brighten, one after the other, then lines join them
        const float starsBy = 9, linesBy = 24;
        var soft = Vector3.Lerp(shape.Colour, Vector3.One, 0.25f);
        for (var i = 0; i < shape.Lines.Length; i++)
        {
            var begun = starsBy - 2 + (linesBy - starsBy) * i / shape.Lines.Length;
            var drawn = Math.Clamp((age - begun) / 1.6f, 0, 1);
            if (drawn <= 0) continue;
            var (a, b) = (Way(shape.Stars[shape.Lines[i].A]), Way(shape.Stars[shape.Lines[i].B]));
            var run = b - a;
            var gap = MathF.Min(0.3f, 0.010f / run.Length());               // a little room around each star
            var end = Vector3.Normalize(a + run * (gap + (1 - 2 * gap) * drawn));
            var start = Vector3.Normalize(a + run * gap);
            var side = Vector3.Normalize(Vector3.Cross(a, run)) * 0.0024f;
            Corner C(Vector3 w, float s, float alpha) => At(camera.Eye + (w + side * s) * (0.915f * town.ToSky(camera.Eye, w)), soft, alpha);
            var light = 0.62f * gone * (1 + 0.12f * MathF.Sin(age * 1.3f + i));
            // brightest in its middle
            Corners.AddRange([C(start, 1, 0), C(start, 0, light), C(end, 0, light), C(start, 1, 0), C(end, 0, light), C(end, 1, 0)]);
            Corners.AddRange([C(start, -1, 0), C(end, 0, light), C(start, 0, light), C(start, -1, 0), C(end, -1, 0), C(end, 0, light)]);
        }
        for (var i = 0; i < shape.Stars.Length; i++)
        {
            var light = Math.Clamp((age - (starsBy - 3) * i / shape.Stars.Length) / 3, 0, 1) * gone;
            if (light <= 0) continue;
            var twinkle = 1 + 0.15f * MathF.Sin(age * (1.7f + i % 5 * 0.4f) + i);
            Dot(town, camera, Way(shape.Stars[i]), 170, shape.Colour, 0.45f * light * twinkle, 0.912f);
            Dot(town, camera, Way(shape.Stars[i]), 72, Vector3.One, light * twinkle, 0.910f);
        }
    }

    private static Shape[] MakeShapes()
    {
        static (Vector2[], (int, int)[]) Of(string text)                   // lines of points, "x,y x,y ..." with | between lines; the same point is one star
        {
            var (stars, lines) = (new List<Vector2>(), new List<(int, int)>());
            foreach (var path in text.Split('|'))
            {
                var last = -1;
                foreach (var word in path.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var xy = word.Split(',');
                    Vector2 p = new(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
                    var i = stars.IndexOf(p);
                    if (i < 0) { i = stars.Count; stars.Add(p); }
                    if (last >= 0) lines.Add((last, i));
                    last = i;
                }
            }
            return ([.. stars], [.. lines]);
        }
        Shape S(string name, Vector3 colour, string text) { var (stars, lines) = Of(text); return new(name, colour, stars, lines); }
        // Drawn after the element icons that the game shows on gear and spells
        return
        [
            S("Earth", new(0.92f, 0.70f, 0.42f), "0,1 0.42,0.52 0.66,0 0.42,-0.52 0,-1 -0.42,-0.52 -0.66,0 -0.42,0.52 0,1|0,0.42 0.24,0 0,-0.42 -0.24,0 0,0.42"),
            S("Water", new(0.45f, 0.85f, 1), "-0.72,0.92 0,0.78 0.72,0.92 0.38,0.58 0.72,0.24 0,0.36 -0.72,0.24 -0.38,0.58 -0.72,0.92|0.72,0.24 0.38,-0.12 0.72,-0.5 0,-0.36 -0.72,-0.5 -0.38,-0.12 -0.72,0.24|0.72,-0.5 0.62,-0.92 -0.62,-0.92 -0.72,-0.5"),
            S("Fire", new(1, 0.62f, 0.25f), "-0.74,0.95 -0.62,0.3 -0.3,0.12 -0.26,0.62 0,1 0.26,0.62 0.3,0.12 0.62,0.3 0.74,0.95|-0.3,0.12 -0.62,-0.38 -0.34,-0.92 0.34,-0.92 0.62,-0.38 0.3,0.12|0,0.1 -0.2,-0.4 0,-0.62 0.2,-0.4 0,0.1"),
            S("Wood", new(0.62f, 1, 0.62f), "-0.3,-0.95 -0.68,-0.6 -0.78,0.1 -0.5,0.74 0,1 0.5,0.74 0.78,0.1 0.68,-0.6 0.3,-0.95|-0.3,-0.95 -0.3,-0.45 -0.44,0.05 -0.24,0.46 0.24,0.46 0.44,0.05 0.3,-0.45 0.3,-0.95|0,0.2 -0.16,-0.05 0,-0.28 0.16,-0.05 0,0.2"),
            S("Thunder", new(1, 0.96f, 0.40f), "0,1 0.3,0.42 0.8,0 0.3,-0.42 0,-1 -0.3,-0.42 -0.8,0 -0.3,0.42 0,1|0,0.46 0.32,0 0,-0.46 -0.32,0 0,0.46"),
            S("Darkness", new(0.92f, 0.40f, 1), "-0.42,0.95 -0.12,0.86 -0.2,0.4 -0.6,0.02 -0.9,0.14 -0.74,0.62 -0.42,0.95|0.42,0.95 0.12,0.86 0.2,0.4 0.6,0.02 0.9,0.14 0.74,0.62 0.42,0.95|0,-0.24 -0.34,-0.42 -0.36,-0.8 -0.1,-0.68 0.1,-0.68 0.36,-0.8 0.34,-0.42 0,-0.24"),
            // the two other icons of the STATUS page: heart and body
            S("Heart", new(1, 0.42f, 0.55f), "0,0.50 0.20,0.82 0.50,0.93 0.80,0.78 0.93,0.42 0.80,0.02 0.45,-0.42 0,-0.90 -0.45,-0.42 -0.80,0.02 -0.93,0.42 -0.80,0.78 -0.50,0.93 -0.20,0.82 0,0.50"),
            S("Body", new(0.32f, 1, 0.36f), "0,1 0.24,0.92 0.28,0.64 0.15,0.47 0.46,0.38 0.66,0.18 0.66,-0.24 0.45,-0.26 0.42,0.08 0.36,-0.30 0.38,-0.96 0.09,-0.96 0,-0.34 -0.09,-0.96 -0.38,-0.96 -0.36,-0.30 -0.42,0.08 -0.45,-0.26 -0.66,-0.24 -0.66,0.18 -0.46,0.38 -0.15,0.47 -0.28,0.64 -0.24,0.92 0,1"),
            // the signs of the four root towns
            S("Delta", new(0.40f, 0.72f, 1), "0,0.90 0.92,-0.72 -0.92,-0.72 0,0.90"),
            S("Theta", new(1, 0.80f, 0.42f), "0,0.95 0.40,0.82 0.66,0.42 0.72,0 0.66,-0.42 0.40,-0.82 0,-0.95 -0.40,-0.82 -0.66,-0.42 -0.72,0 -0.66,0.42 -0.40,0.82 0,0.95|-0.40,0 0.40,0"),
            S("Lambda", new(0.72f, 0.52f, 1), "-0.78,-0.88 0,0.92 0.78,-0.88"),
            S("Sigma", new(1, 0.52f, 0.36f), "0.68,0.60 0.68,0.90 -0.68,0.90 0.12,0 -0.68,-0.90 0.68,-0.90 0.68,-0.60"),
            // the head of the Grunty on the Epitaph Logger's icon
            S("Grunty", new(0.88f, 0.92f, 1), "0,0.45 0.23,0.40 0.43,0.22 0.58,-0.05 0.67,-0.32 0.75,-0.57 0.67,-0.75 0.48,-0.90 0.23,-0.98 0,-1 -0.23,-0.98 -0.48,-0.90 -0.67,-0.75 -0.75,-0.57 -0.67,-0.32 -0.58,-0.05 -0.43,0.22 -0.23,0.40 0,0.45|0,0.45 0.05,0.68 -0.04,0.87 -0.22,0.98 -0.46,0.93|0,0.45 0.13,0.63 0.28,0.75 0.46,0.79 0.63,0.70 0.75,0.57|-0.30,-0.24 -0.36,-0.12 -0.50,-0.12 -0.57,-0.24 -0.50,-0.36 -0.36,-0.36 -0.30,-0.24|0.32,-0.24 0.38,-0.12 0.52,-0.12 0.59,-0.24 0.52,-0.36 0.38,-0.36 0.32,-0.24|-0.16,-0.67 -0.28,-0.60 -0.40,-0.67 -0.28,-0.74 -0.16,-0.67|0.18,-0.67 0.30,-0.60 0.42,-0.67 0.30,-0.74 0.18,-0.67"),
        ];
    }

    // --- fog ---
    // Thin sheets across the picture, one behind the other. What stands farther away has more of them in front, so it fades as in real fog.
    // They thin out upwards, and slow banks of fog drift through the town.
    // Foot = where it is thickest, top = how fast it thins above that, wind = how fast it drifts, thin = how much of it there is
    private void Fog(Camera camera, double time, float much, Vector3 colour, float from, float to, float top, float foot, float wind, int sheets, float back = -0.6f, float uneven = 1, float thin = 1)
    {
        var ratio = MathF.Pow(to / from, 1f / (sheets - 1));
        var drift = new Vector3((float)(time * 34 * wind % 1000000), (float)(time * 19 * wind % 1000000), 0);
        Span<Corner> grid = stackalloc Corner[(Across + 1) * (Down + 1)];
        for (var i = sheets - 1; i >= 0; i--)
        {
            var far = from * MathF.Pow(ratio, i);
            var thick = far * (ratio - 1);                                 // each stands for the air up to the next
            for (var y = 0; y <= Down; y++)
                for (var x = 0; x <= Across; x++)
                {
                    var at = camera.Eye + camera.Ahead * far + camera.Right * (far * camera.Wide * 1.35f * (2f * x / Across - 1)) + camera.Up * (far * camera.High * 1.35f * (2f * y / Down - 1));
                    var bank = 0.75f + uneven * (0.55f * Noise((at + drift) / 1500) + 0.3f * Noise((at + drift * back) / 620));
                    var high = MathF.Exp(-MathF.Max(0, at.Z - foot) / top);
                    var alpha = 1 - MathF.Exp(-thick / to * 2.4f * thin * MathF.Max(0.1f, bank) * high);
                    grid[y * (Across + 1) + x] = At(at, colour * (0.94f + 0.12f * bank), much * MathF.Min(0.6f, alpha));
                }
            for (var y = 0; y < Down; y++)
                for (var x = 0; x < Across; x++)
                {
                    var k = y * (Across + 1) + x;
                    Corners.AddRange([grid[k], grid[k + 1], grid[k + Across + 2], grid[k], grid[k + Across + 2], grid[k + Across + 1]]);
                }
        }
    }

    // Smooth, from -1 to 1
    private static float Noise(Vector3 p) =>
        (MathF.Sin(p.X * 1.7f + 1.3f * MathF.Sin(p.Y * 1.1f)) + MathF.Sin(p.Y * 1.9f + 1.1f * MathF.Sin(p.Z * 1.3f + p.X * 0.7f)) + MathF.Sin(p.Z * 2.3f + p.X * 0.9f - p.Y * 0.6f)) / 3;
}
