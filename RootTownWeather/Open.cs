using System.Numerics;

namespace RootTownWeather;

// The towns under an open sky, with day and night: Dun Loireag and those after it. Air.cs has worked out what there is to see.
public sealed partial class Sky
{
    private const int GlowAcross = 14, GlowUp = 8, GreyAcross = 24, GreyUp = 7, Folds = 44, Drops = 900, Flakes = 560, BowSides = 36;
    public const int BoltCorners = Bolts * 21 * 18, GlowCorners = GlowAcross * GlowUp * 6, GreyCorners = GreyAcross * GreyUp * 6, AuroraCorners = 3 * Folds * 3 * 6, BowCorners = BowSides * 7 * 6, StormAcross = 150, StormCorners = StormAcross / 2 * 5 * 6 + 3 * (16 * 4 + 14) * 6;

    /// <summary>Lightning at this moment, 0 to 1.</summary>
    public float Flash(Town town, double time, Air air)
    {
        var storm = air.Much(Look.Storm);
        if (storm <= 0) return 0;
        var most = 0f;
        for (var i = 0; i < Bolts; i++) most = MathF.Max(most, Bolt(time, i).Light);
        return most * storm * FlashMuch;
    }

    // Lightning in the clouds below: some places take turns, each with two or three soft flashes in a row, then nothing for some seconds
    private const int Bolts = 3, BoltAcross = 16, BoltRings = 4;
    private static (float Light, float Side, float Far, ulong Seed) Bolt(double time, int i)
    {
        var every = 7.3 + 2.9 * i;
        var count = (long)Math.Floor(time / every);
        float U(int k) => Weather.Unit(Weather.Mix(count * Bolts + i, 80 + k));
        if (U(0) < 0.25f) return default;
        var t = (float)(time - count * every - U(1) * (every - 1.6));
        if (t is < 0 or > 1.5f) return default;
        static float Pulse(float t) => t < 0 ? 0 : MathF.Min(1, t / 0.05f) * MathF.Exp(-t * 6);
        var light = MathF.Max(Pulse(t), MathF.Max(0.8f * Pulse(t - 0.22f - 0.1f * U(2)), U(3) > 0.5f ? 0.6f * Pulse(t - 0.62f) : 0));
        return (light, U(4) * MathF.Tau, 12500 + 8500 * U(5), Weather.Mix(count, 90 + i));
    }

    // The same, as bright as the player wants it
    private (float Light, float Side, float Far, ulong Seed) Lit(double time, int i) => Bolt(time, i) is var b ? b with { Light = b.Light * FlashMuch } : default;

    private const float Heard = 0.55f;
    private static bool Seen(ulong seed) => Weather.Unit(Weather.Mix((long)seed, 1)) <= 0.6f;

    /// <summary>The flashes with a bolt that is near enough to be heard: when, how far (0 = the nearest, 1 = only just heard), a number to tell them apart, and where. Those that began in this stretch of time.</summary>
    public static IEnumerable<(double At, float Far, ulong Seed, Vector3 Place)> Strikes(double from, double to)
    {
        for (var i = 0; i < Bolts; i++)
        {
            var every = 7.3 + 2.9 * i;
            for (var count = (long)Math.Floor(from / every); count * every <= to; count++)
            {
                float U(int k) => Weather.Unit(Weather.Mix(count * Bolts + i, 80 + k));
                var (at, seed) = (count * every + U(1) * (every - 1.6), Weather.Mix(count, 90 + i));
                if (U(0) >= 0.25f && Seen(seed) && U(5) < Heard && at >= from && at < to) yield return (at, U(5) / Heard, seed, Direction(U(4) * MathF.Tau, 0) * (12500 + 8500 * U(5)));
            }
        }
    }

    // The storm below: dark towers of cloud all around, up to the fort's height, and the light of the lightning in them
    private void Storm(Town town, Camera camera, double time, float much, Vector3 colour, float flashes, float high)
    {
        const int across = StormAcross, up = 5;
        var drift = (float)(time * 0.0016 % 1000);
        ReadOnlySpan<float> rows = [0, 0.45f, 0.72f, 0.90f, 0.985f, 1.01f];
        var (us, tops) = (rows.ToArray(), new float[across]);
        for (var x = 0; x < across; x++)                                  // round heads, small ones on big ones
        {
            var a = x * MathF.Tau / across;
            static float Head(float v) => MathF.Sqrt(MathF.Abs(MathF.Sin(v)));
            tops[x] = 0.012f + 0.040f * Head(a * 3.5f + 40 * drift * 0.1f) * Head(a * 5.5f + 1.3f) + 0.030f * Head(a * 11 + 2.1f + drift) * Head(a * 6.5f + 0.7f) + 0.020f * Head(a * 23 + 0.4f - drift);
            tops[x] *= high;
        }
        Corner C(int x, int y)
        {
            var a = (x % across) * MathF.Tau / across;
            var (sin, cos) = MathF.SinCos(a);
            var (top, u) = (tops[x % across], us[y]);
            var way = Direction(a, -0.13f + (top + 0.13f) * u);
            var puff = Math.Clamp(0.5f + 0.7f * Noise(new Vector3(cos * 19, sin * 19, u * 5 + drift)), 0, 1);
            var c = colour * (0.45f + 0.80f * u * u * puff + (y >= up - 2 ? 0.45f * (y >= up - 1 ? 1 : 0.4f) : 0));
            for (var i = 0; i < Bolts; i++)                               // lit from inside
            {
                var (light, side, _, _) = Lit(time, i);
                if (light <= 0) continue;
                var off = MathF.Abs(MathF.IEEERemainder(a - side, MathF.Tau));
                c += new Vector3(0.62f, 0.66f, 0.95f) * (flashes * light * 0.85f * MathF.Max(0, 1 - off / 0.55f) * (0.45f + 0.55f * puff));
            }
            return OnSky(town, camera, way, c, much * (y == up ? 0 : 0.97f), 0.90f);
        }
        for (var x = 0; x < across; x++)
        {
            if (!camera.Facing(town.Pin(camera.Eye, Direction((x + 0.5f) * MathF.Tau / across, 0)), 0.2f)) continue;
            for (var y = 0; y < up; y++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
        }
        for (var i = 0; i < Bolts; i++)
        {
            var (light, side, far, seed) = Lit(time, i);
            if (light * flashes < 0.01f) continue;
            light *= flashes;
            var (sin, cos) = MathF.SinCos(side);
            Vector3 middle = new(cos * far, sin * far, town.CloudSea);
            // a glow in the clouds, ragged like them
            Corner G(int ring, int k)
            {
                var (s, c) = MathF.SinCos((k % BoltAcross) * MathF.Tau / BoltAcross);
                var rag = 1 + 0.35f * MathF.Sin(k % BoltAcross * 2.4f + seed % 7);
                var r = ring / (float)BoltRings;
                return At(middle + new Vector3(c, s, 0) * (r * rag * (2600 + far * 0.16f)), new(0.72f, 0.76f, 1), much * light * 0.95f * (1 - r) * (1.15f - 0.5f * r) / 1.15f);
            }
            for (var ring = 0; ring < BoltRings; ring++)
                for (var k = 0; k < BoltAcross; k++) Four(G(ring, k), G(ring + 1, k), G(ring + 1, k + 1), G(ring, k + 1));
            // and now and then the bolt itself, running over the clouds
            if (!Seen(seed)) continue;
            var at = middle + new Vector3(0, 0, 60);
            var heading = side + MathF.PI / 2 + (Weather.Unit(Weather.Mix((long)seed, 2)) - 0.5f);
            for (var k = 0; k < 14; k++)
            {
                var turn = heading + 1.7f * (Weather.Unit(Weather.Mix((long)seed, 10 + k)) - 0.5f);
                var next = at + new Vector3(MathF.Cos(turn), MathF.Sin(turn), 0.9f * (Weather.Unit(Weather.Mix((long)seed, 40 + k)) - 0.42f)) * (far * 0.045f);
                var wide = Vector3.Normalize(Vector3.Cross(next - at, at - camera.Eye)) * (far * 0.0019f * (1 - k / 16f));
                var (hot, soft) = (new Vector3(0.95f, 0.96f, 1), much * MathF.Min(1, light * 1.3f));
                Four(At(at - wide, hot, soft), At(at + wide, hot, soft), At(next + wide, hot, soft), At(next - wide, hot, soft));
                at = next;
            }
        }
    }

    private void Open(Town town, Camera camera, double time, Air air)
    {
        var hour = air.Hour;
        var (rain, fog, snow) = (air.Much(Look.Rain), air.Much(Look.Fog), air.Much(Look.Snow));
        var (bank, storm) = (air.Much(Look.CloudBank), air.Under ? 0 : air.Much(Look.Storm));
        var above = air.Under ? air.Much(Look.Storm) : 0;
        var (rainy, snowy, misty) = (air.Below(Look.Rain), air.Below(Look.Snow), air.Below(Look.Fog));    // what lies below Fort Ouph
        var (wind, sunny, flies) = (air.Much(Look.Wind), air.Much(Look.Sunbeams), air.Much(Look.Fireflies) + air.Much(Look.BlueFireflies) + air.Much(Look.PinkFireflies) + air.Much(Look.RainbowFireflies));
        var towers = storm + rainy;
        var covered = Math.Clamp(rain + snow + 0.92f * fog, 0, 1);
        var stars = Math.Clamp(hour.Night * 1.8f - 0.8f, 0, 1) * (1 - covered) * (1 - bank);          // they stay during the game's own show in Mac Anu, whose sky has none
        if (town.Number == Towns.DunLoireag.Number) stars *= 1 - Tone.Candle;  // an addon with a night of its own has its own stars there
        var rest = GameSkyMost - (town.Canals ? ClockCorners : 0) - (hour.Gold > 0 ? GlowCorners : 0) - (covered > 0 || bank > 0 ? GreyCorners : 0) - (air.Aurora > 0 ? AuroraCorners : 0) - (air.Rainbow > 0 ? BowCorners : 0)
            - (rain > 0 ? Drops * 3 : 0) - (snow > 0 ? Flakes * 6 : 0) - (fog > 0 || bank > 0 ? FogCorners : 0) - (towers > 0 ? StormCorners : 0) - (above > 0 ? BoltCorners : 0) - (misty > 0 ? SeaCorners : 0) - (wind > 0 && !air.Over ? LeafCorners : 0) - 36;
        var big = air.Much(Look.BigShower);
        if (big > 0) rest -= BigCorners;
        var meteors = Weather.InSky(town, air, Look.Meteors);
        if (meteors > 0.019f) rest -= MeteorCorners - 36;
        var lights = air.Dark > 0.3f && (Math.Max(fog, bank) > 0.02f || town.Fronts.Length > 0 || town.ClearGlow > 0);
        if (lights) rest -= FogLightCorners;
        if (air.Dark > 0.02f) rest -= GateCorners;
        var fort = town.Number == Towns.FortOuph.Number && hour.Night > 0.05f;
        if (fort) rest -= FortCorners;
        if (town.Canals)
        {
            Blue(town, camera, time, (1 - Math.Clamp(hour.Night * 1.6f, 0, 1)) * (1 - Math.Clamp(hour.Gold * 1.3f, 0, 1)) * (1 - 0.6f * covered));
            rest -= CanalCorners - (rain > 0 ? 0 : RingCorners);
        }
        if (stars > 0.01f)
        {
            Stars(town, camera, time, stars * (1 - 0.25f * air.Aurora), Math.Min(rest, 4600));
            stars *= air.OwnSky;
            if (stars > 0.01f) Meteors(town, camera, time, air.Turn, meteors, stars);
            if (Weather.InSky(town, air, Look.MilkyWay) is > 0.01f and var milky) Lights(room => MilkyWay(town, camera, time, milky * stars * (1 - 0.5f * air.Aurora), room / 2));
            if (big > 0.01f) BigShower(town, camera, time, air, big, stars);
        }
        if (air.Now == Look.Fireworks || air.Was == Look.Fireworks) Lights(room => Fireworks(town, camera, time, air, room - (fort ? FortCorners : 0)));
        if (air.Aurora > 0.01f) Aurora(town, camera, time, air.Aurora);
        if (hour.Gold > 0.01f) Glow(town, camera, hour, (1 - 0.8f * covered) * (1 - bank));
        if (wind > 0.01f) Lights(_ => Racing(town, camera, time, wind, air.Lit(new(1, 1, 1), new(0.24f, 0.29f, 0.46f))));
        if (sunny > 0.01f && air.Over) Lights(_ => Falls(town, camera, sunny, air.Lit(new(1, 0.95f, 0.78f), new(0.40f, 0.48f, 0.72f))));
        if (sunny > 0.01f && !air.Over)
        {
            Lights(_ => Broken(town, camera, time, sunny, air.Lit(new(1, 1, 1), new(0.26f, 0.31f, 0.48f)), air.Lit(new(0.60f, 0.67f, 0.80f), new(0.11f, 0.14f, 0.25f))));
            Lights(_ => Rays(town, camera, time, sunny, air.Lit(new(1, 0.94f, 0.74f), new(0.36f, 0.44f, 0.68f))));
        }
        if (misty > 0.01f) Sea(town, camera, time, misty, air.Lit(new(0.82f, 0.87f, 0.95f), new(0.17f, 0.21f, 0.34f)));
        if (towers > 0.01f)
        {
            var (day, dark) = (new Vector3(0.40f, 0.43f, 0.51f) * storm + new Vector3(0.52f, 0.56f, 0.63f) * rainy, new Vector3(0.085f, 0.10f, 0.17f) * storm + new Vector3(0.10f, 0.12f, 0.20f) * rainy);
            Storm(town, camera, time, Math.Min(1, storm + 0.95f * rainy), air.Lit(day / towers, dark / towers), storm, (storm + 0.75f * rainy) / towers);
        }
        // at dusk and dawn the big clouds are lit red from the side
        var red = Vector3.Lerp(Vector3.One, new(1.02f, 0.66f, 0.56f), hour.Gold * (1 - hour.Night * 0.6f));
        if (snowy > 0.01f) Lights(_ => Puffs(town, camera, time, snowy, air.Lit(new(1, 1, 1.02f), new(0.27f, 0.33f, 0.52f)) * red, air.Lit(new(0.50f, 0.59f, 0.78f), new(0.10f, 0.13f, 0.24f))));
        if (wind > 0.01f && air.Over) Lights(_ => Puffs(town, camera, time, wind, air.Lit(new(1, 1, 1.02f), new(0.27f, 0.33f, 0.52f)) * red, air.Lit(new(0.50f, 0.59f, 0.78f), new(0.10f, 0.13f, 0.24f)), true));
        if (bank > 0.01f) Grey(town, camera, time, bank, air.Lit(town.FogColour, NightBank));
        if (covered > 0.01f) Grey(town, camera, time, covered * 0.9f, air.Lit(rain > snow ? new(0.50f, 0.55f, 0.61f) : new(0.68f, 0.73f, 0.79f), Vector3.Lerp(new(0.055f, 0.07f, 0.115f), NightFog, fog)) * (1 - 0.24f * above), above);
        if (above > 0.01f) Lightning(town, camera, time, above);
        if (air.Rainbow > 0.01f) Rainbow(town, camera, air.Rainbow, false);
        if (air.Rainbow > 0.01f && air.Double) Lights(_ => Rainbow(town, camera, air.Rainbow, true));
        if (town.Canals) Canal(town, camera, time, air, rain);
        if (fog > 0.003f) Fog(camera, time, fog, air.Lit(town.FogColour, NightFog), town.FogFrom, town.FogTo, town.FogTop, camera.Eye.Z - 200, 1, town.Canals ? CanalSheets : Sheets);
        if (town.Canals && fog > 0.003f)
        {
            if (hour.Night > 0.05f) { Lights(room => LampLight(camera, hour.Night, fog, Math.Min(room, AllLampCorners))); Lights(room => Lanterns(camera, time, hour.Night, fog, room)); }
            ShipLights(town, camera, fog * (0.35f + 0.65f * hour.Night), Free - 36);
        }
        if (bank > 0.003f)
        {
            // The fort drifts through a cloud: mostly only white, and now and then it gets a little thinner
            var thin = 0.5f + 0.5f * Noise(new Vector3((float)(time * 0.021 % 10000), 7, (float)(time * 0.013 % 10000)));
            Fog(camera, time, MathF.Min(1, bank * 1.15f), air.Lit(town.FogColour, NightBank), town.FogFrom, town.FogTo * (0.62f + 1.1f * thin * thin), town.FogTop, camera.Eye.Z, 5, Sheets);
        }
        GateLight(town, camera, time, air.Dark, Math.Max(fog, bank));
        if (fort) Lights(room => Fort(camera, air, bank, room));
        if (lights) FogLights(town, camera, time, air, Math.Max(fog, bank), Free - 36 - (rain > 0 ? Drops * 3 : 0) - (snow > 0 ? Flakes * 6 : 0));
        if (rain > 0.01f) Rounded((round, room) => Rain(camera, time, rain, air.Lit(new(0.80f, 0.86f, 0.93f), new(0.36f, 0.42f, 0.56f)), round, room));
        if (wind > 0.01f && !air.Over) Rounded((round, room) => Wind(camera, time, wind, air.Lit(new(1, 1, 1), new(0.42f, 0.48f, 0.66f)), round, room));
        if (flies > 0.01f) 
        {
            var (blue, pink, all) = (air.Much(Look.BlueFireflies) / flies, air.Much(Look.PinkFireflies) / flies, air.Much(Look.RainbowFireflies) / flies);
            var colour = new Vector3(0.80f, 1, 0.28f) * Math.Max(0, 1 - blue - pink) + new Vector3(0.25f, 0.62f, 1) * blue + new Vector3(1, 0.34f, 0.72f) * pink;
            Lights(room => Fireflies(camera, time, flies, colour, all, room));
        }
        if (snow > 0.01f) Rounded((round, room) => Snow(camera, time, snow, air.Lit(new(1, 1, 1), new(0.52f, 0.58f, 0.76f)), round, room));
        // the far ones first, the near ones over them; those have the room that was always theirs
        void Rounded(Action<int, int> draw)
        {
            for (var round = Rounds.Length - 1; round > 0; round--) { var r = round; Lights(room => draw(r, room)); }
            draw(0, Free);
        }
    }

    private Corner OnSky(Town town, Camera camera, Vector3 way, Vector3 colour, float alpha, float depth)
    {
        way = town.Pin(camera.Eye, way);
        return At(camera.Eye + way * (depth * town.ToSky(camera.Eye, way)), colour, alpha * _ownSky);
    }
    private float _ownSky = 1;                                            // Air.OwnSky of what is being drawn

    private void Four(Corner a, Corner b, Corner c, Corner d) => Corners.AddRange([a, b, c, a, c, d]);

    // The red of dusk and dawn, over the side where the sun goes down or comes up
    private void Glow(Town town, Camera camera, Hour hour, float much)
    {
        var side = hour.Evening ? town.SunSide : town.SunSide + MathF.PI;
        Corner C(int x, int y)
        {
            var (a, u) = (2f * x / GlowAcross - 1, y / (float)GlowUp);
            var way = Direction(side + a * 1.75f, -0.10f + 0.95f * u * u);
            var near = MathF.Pow(MathF.Max(0, 1 - a * a), 1.3f);
            var colour = Vector3.Lerp(new(1, 0.62f, 0.24f), Vector3.Lerp(new(0.98f, 0.36f, 0.26f), new(0.56f, 0.26f, 0.50f), Math.Clamp(u * 1.7f - 0.7f, 0, 1)), Math.Clamp(u * 2.4f, 0, 1));
            return OnSky(town, camera, way, colour, much * hour.Gold * near * MathF.Pow(1 - u, 0.9f) * (y == 0 ? 0.7f : 0.85f), 0.93f);
        }
        for (var y = 0; y < GlowUp; y++)
            for (var x = 0; x < GlowAcross; x++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
    }

    // Clouds all over the sky, for rain and snow
    private void Grey(Town town, Camera camera, double time, float much, Vector3 colour, float storm = 0)
    {
        var drift = new Vector3((float)(time * 0.004 % 1000), (float)(time * 0.0025 % 1000), 0);
        Corner C(int x, int y)
        {
            var up = -0.08f + (MathF.PI / 2 + 0.08f) * y / GreyUp;
            var way = Direction((x % GreyAcross) * MathF.Tau / GreyAcross, up);
            var heavy = Noise(new Vector3(way.X / (0.35f + MathF.Max(0, way.Z)), way.Y / (0.35f + MathF.Max(0, way.Z)), 0) * 1.6f + drift);
            var c = colour * (1 + (0.16f + 0.22f * storm) * heavy) * (1.10f - 0.20f * MathF.Max(0, way.Z));
            for (var i = 0; storm > 0 && i < Bolts; i++)                  // lit from inside
            {
                var (light, side, far, _) = Lit(time, i);
                if (light <= 0) continue;
                var near = MathF.Max(0, (Vector3.Dot(way, Direction(side, Above(far))) - 0.55f) / 0.45f);
                c += new Vector3(0.50f, 0.54f, 0.82f) * (light * storm * (0.06f + 0.60f * near * near) * (1 + 0.5f * heavy));
            }
            return OnSky(town, camera, way, c, much, 0.915f);
        }
        for (var y = 0; y < GreyUp; y++)
            for (var x = 0; x < GreyAcross; x++) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
    }

    // The storm of Fort Ouph from below: the same flashes at the same moments, in the clouds overhead, and now and then a bolt that comes down out of them
    private static float Above(float far) => 0.72f - 0.36f * (far - 12500) / 8500;
    private void Lightning(Town town, Camera camera, double time, float much)
    {
        for (var i = 0; i < Bolts; i++)
        {
            var (light, side, far, seed) = Lit(time, i);
            if (light < 0.01f || !Seen(seed)) continue;
            void Run(float a, float up, float down, int steps, int dice, float wide)
            {
                for (var k = 0; k < steps; k++)
                {
                    var (b, to) = (a + 0.085f * (Weather.Unit(Weather.Mix((long)seed, dice + k)) - 0.5f), up - (up - down) / (steps - k) * (0.6f + 0.8f * Weather.Unit(Weather.Mix((long)seed, dice + 30 + k)) * (k < steps - 1 ? 1 : 0.5f)));
                    var (from, next) = (Direction(a, up), Direction(b, to));
                    if (camera.Facing(town.Pin(camera.Eye, from), 0.1f))
                    {
                        var across = Vector3.Normalize(Vector3.Cross(next - from, from)) * (wide * (1 - 0.6f * k / steps));
                        var (hot, soft) = (new Vector3(0.95f, 0.96f, 1), much * MathF.Min(1, light * 1.3f) * (k == 0 ? 0.35f : 1));
                        Corner S(Vector3 way, float s) => OnSky(town, camera, Vector3.Normalize(way), hot, s, 0.91f);
                        Four(S(from - across, k == 0 ? 0 : soft), S(from + across, k == 0 ? 0 : soft), S(next + across, soft), S(next - across, soft));
                        Four(S(from - across * 5, 0), S(from, soft * 0.30f), S(next, soft * 0.30f), S(next - across * 5, 0));
                        Four(S(from, soft * 0.30f), S(from + across * 5, 0), S(next + across * 5, 0), S(next, soft * 0.30f));
                    }
                    (a, up) = (b, to);
                    if (dice == 10 && k is 4 or 7) Run(a, up, up - 0.10f, 4, 100 + 40 * k, wide * 0.5f);     // side arms
                }
            }
            Run(side, Above(far), -0.02f, 13, 10, 0.0032f);
        }
    }

    // Big fluffy clouds around Fort Ouph, each a heap of round soft puffs, white on top and blue underneath: a slow ring of them while it snows in Dun Loireag, and in the wind
    // smaller ones that fly past on both sides. The islands around the fort reach 21,250 out, and a flat puff that touches one is cut in two by its wall. So all of them fly behind the islands
    private const int Heaps = 24, HeapPuffs = 6, PuffSides = 9;
    public const int PuffCorners = 12 * HeapPuffs * PuffSides * 15, SeaCorners = 12000;
    public const float HeapsFrom = 24300;
    private void Puffs(Town town, Camera camera, double time, float much, Vector3 lit, Vector3 shade, bool race = false)
    {
        static float U(int heap, int k) => Weather.Unit(Weather.Mix(heap, 300 + k));
        var heaps = Enumerable.Range(0, Heaps).Select(h =>
        {
            var far = HeapsFrom + 500 * U(h, 1);
            if (!race)
            {
                var (sin, cos) = MathF.SinCos((h + 0.6f * U(h, 0)) * MathF.Tau / Heaps + (float)(time * 0.00035 % MathF.Tau));
                return (Index: h, At: new Vector3(cos * far, sin * far, town.CloudSea + 150), Size: 1500 + 900 * U(h, 2), Soft: much);
            }
            // all equally fast, so that none overtakes another; they come up where the wind comes from, and go where it blows to
            var gone = (float)(((h / 2 + 0.7f * U(h, 3)) / (Heaps / 2) + time / 95) % 1);
            var (s, c) = MathF.SinCos((1 - gone) * MathF.PI);
            return (Index: h, At: (Blows * c + Across0 * (h % 2 == 0 ? s : -s)) * far + new Vector3(0, 0, town.CloudSea + 100), Size: 1150 + 850 * U(h, 6), Soft: much * Ease(Math.Clamp(MathF.Min(gone, 1 - gone) / 0.10f, 0, 1)));
        }).Where(h => h.Soft > 0.01f && camera.Sees(h.At, h.Size * 2.2f)).OrderByDescending(h => (h.At - camera.Eye).LengthSquared());
        var room = PuffCorners;
        foreach (var (h, at, size, soft) in heaps)
        {
            if ((room -= HeapPuffs * PuffSides * 15) < 0) return;
            var way = Vector3.Normalize(at - camera.Eye);
            var right = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ));
            for (var p = 0; p < HeapPuffs; p++)
            {
                // the tall one in the middle at the back, the low ones before it on both sides
                var side = p == 0 ? 0 : (p % 2 == 0 ? 1 : -1) * (0.42f + 0.30f * (p / 2) + 0.22f * U(h, 10 + p));
                var big = size * (p == 0 ? 1.12f : 0.98f - 0.09f * p + 0.22f * U(h, 20 + p));
                var middle = at + right * (side * size) + Vector3.UnitZ * (size * (p == 0 ? 0.72f : 0.50f - 0.09f * p + 0.25f * U(h, 30 + p))) - way * (size * 0.04f * p);
                Corner P(int ring, int k)
                {
                    k %= PuffSides;
                    var (sin, cos) = MathF.SinCos(k * MathF.Tau / PuffSides + p);
                    var r = ring switch { 0 => 0, 1 => 0.50f, 2 => 0.76f, _ => 1.08f } * (1 + 0.09f * MathF.Sin(k * 2.7f + h + 2 * p));
                    var high = r * sin * 0.85f;
                    return At(middle + right * (cos * big * r) + Vector3.UnitZ * (high * big), Vector3.Lerp(shade, lit, Math.Clamp(0.50f + 0.62f * high + 0.14f * (middle.Z - at.Z) / size, 0, 1)), soft * ring switch { 0 => 0.96f, 1 => 0.86f, 2 => 0.46f, _ => 0 });
                }
                for (var k = 0; k < PuffSides; k++)
                {
                    Corners.AddRange([P(0, 0), P(1, k), P(1, k + 1)]);
                    Four(P(1, k), P(2, k), P(2, k + 1), P(1, k + 1));
                    Four(P(2, k), P(3, k), P(3, k + 1), P(2, k + 1));
                }
            }
        }
    }
    private static float Ease(float u) => u * u * (3 - 2 * u);

    // While Dun Loireag lies in fog: a sea of it below the fort, out to the horizon, that heaves slowly. A flat one cut the islands off in a hard line, so round
    // each island it also climbs up the walls and gets thinner on the way
    private const int SeaAcross = 88, SeaRings = 28, HazeSides = 28, HazeRows = 4;
    private static readonly (Vector2 From, Vector2 To)[] Bridges = [(new(0, -7725), new(0, 6562)), (new(-6562, 0), new(6562, 0)), (new(0, 6562), new(-5028, 9472)), (new(0, 6562), new(5028, 9472)), (new(-5028, 9472), new(-5050, 3800)), (new(5028, 9472), new(5050, 3800)),
        (new(-5050, 3800), new(-6562, 0)), (new(5050, 3800), new(6562, 0)), (new(-6562, 0), new(-3500, -5600)), (new(6562, 0), new(3500, -5600)), (new(-3500, -5600), new(0, -7725)), (new(3500, -5600), new(0, -7725)),
        (new(-12625, 9625), new(-13875, 3750)), (new(11469, 10969), new(13281, 5272)), (new(-2750, -15750), new(3285, -15204))];
    private static float Off(Vector2 at, Vector2 from, Vector2 to) => Vector2.Distance(at, from + (to - from) * Math.Clamp(Vector2.Dot(at - from, to - from) / (to - from).LengthSquared(), 0, 1));
    // each corner belongs to up to six triangles, and is worked out only once
    private readonly Corner?[] seaDone = new Corner?[(SeaRings + 1) * SeaAcross], hazeDone = new Corner?[(HazeRows + 1) * HazeSides];
    private void Sea(Town town, Camera camera, double time, float much, Vector3 colour)
    {
        var (drift, slow) = ((float)(time * 0.030 % 1000), (float)(time * 0.012 % 1000));
        // how high the fog stands at a place, -1 to 1: long swells with smaller ones on them; the small ones end far out, where they would only flicker
        float Swell(float x, float y, float far) => 0.75f * Noise(new Vector3(x / 1500 + drift, y / 1150, slow)) + 0.45f * Noise(new Vector3(y / 640 - drift, x / 720 + 3, slow + 7)) * (1 - Ease(Math.Clamp(far / 12000, 0, 1)));
        // at night the swells need more of a difference to be seen
        var (hollow, crest) = (float.Lerp(0.56f, 0.74f, colour.X / 0.82f), float.Lerp(1.34f, 1.10f, colour.X / 0.82f));
        (float High, Vector3 Colour) Fog(float x, float y)
        {
            var far = MathF.Sqrt(x * x + y * y);
            var high = Swell(x, y, far);
            // the side of a swell that looks to the light is brighter, the other one and the hollows are bluer
            var lit = Math.Clamp(0.5f + 0.55f * high + 0.7f * (high - Swell(x + 300, y + 300, far)), 0, 1);
            return (town.CloudSea + 95 * high, Vector3.Lerp(colour * new Vector3(hollow, hollow + 0.05f, hollow + 0.13f), colour * crest, float.Lerp(lit, 0.75f, Ease(Math.Clamp((far - 11000) / 14000, 0, 1)))));
        }
        Array.Clear(seaDone);
        Corner C(int ring, int k) => seaDone[ring * SeaAcross + k % SeaAcross] ??= SeaCorner(ring, k);
        Corner SeaCorner(int ring, int k)
        {
            var (sin, cos) = MathF.SinCos((k % SeaAcross + 0.5f * (ring & 1)) * MathF.Tau / SeaAcross);
            var far = 25500 * MathF.Pow(ring / (float)SeaRings, 1.55f);
            var (high, tone) = Fog(cos * far, sin * far);
            return At(new(cos * far, sin * far, high), tone, much * (ring == SeaRings ? 0 : ring == SeaRings - 1 ? 0.8f : 0.99f));
        }
        for (var ring = SeaRings - 1; ring >= 0; ring--)
            for (var k = 0; k < SeaAcross; k++)
            {
                var (sin, cos) = MathF.SinCos((k + 0.5f) * MathF.Tau / SeaAcross);
                var far = 25500 * MathF.Pow((ring + 0.5f) / SeaRings, 1.55f);
                if (camera.Sees(new(cos * far, sin * far, town.CloudSea), 1100 + far * 0.06f)) Four(C(ring, k), C(ring + 1, k), C(ring + 1, k + 1), C(ring, k + 1));
            }
        // the far ones first, and of each only the side towards the camera, as the island itself hides the other
        var eye = new Vector2(camera.Eye.X, camera.Eye.Y);
        Span<(float Far, int Index)> order = stackalloc (float, int)[Islands.Length];
        for (var i = 0; i < Islands.Length; i++) order[i] = (-Vector2.Distance(eye, new(Islands[i].X, Islands[i].Y)), i);
        order.Sort();
        foreach (var (away, i) in order)
        {
            var (x, y, wide) = (Islands[i].X, Islands[i].Y, Islands[i].Z);
            if (wide < 1500 || !camera.Sees(new(x, y, town.CloudSea), wide + 1300)) continue;    // the small ones are only bridges
            // never above the horizon as seen from here, or the haze itself would stand before the sky
            var most = Math.Clamp((camera.Eye.Z - town.CloudSea) * (1 + away / 25500) - 130, 150, 900);
            Array.Clear(hazeDone);
            Corner H(int row, int k) => hazeDone[row * HazeSides + k % HazeSides] ??= HazeCorner(row, k % HazeSides);
            Corner HazeCorner(int row, int k)
            {
                var (sin, cos) = MathF.SinCos(k * MathF.Tau / HazeSides);
                // it climbs higher in some places than in others, and that changes slowly
                var climb = 1 + 0.45f * Noise(new Vector3(cos * 1.9f + i, sin * 1.9f, slow * 2 + i * 0.7f));
                var (off, up, thick) = row switch { 0 => (1300f, 110f, 0f), 1 => (640f, 140f, 0.86f), 2 => (340f, 200f, 0.92f), 3 => (210f, 340f, 0.52f), _ => (150f, 640f, 0f) };
                var (ex, ey) = (x + cos * (wide + off), y + sin * (wide + off));
                var (high, tone) = Fog(ex, ey);
                // where a bridge goes off it stays low, as it would cut the bridge in two
                var here = eye - new Vector2(ex, ey);    // thin where it is seen from the side, or its own outline would show before the sea
                var side = Ease(Math.Clamp((cos * here.X + sin * here.Y) / MathF.Max(1, here.Length()) / 0.45f + 0.5f, 0, 1));
                var free = 9999f;
                foreach (var (from, to) in Bridges) free = MathF.Min(free, Off(new(ex, ey), from, to));
                return At(new(ex, ey, high + MathF.Min(up * climb, most * up / 640)), tone, much * thick * side * Ease(Math.Clamp((free - 500) / 700, 0, 1)));
            }
            for (var k = 0; k < HazeSides; k++)
            {
                var (sin, cos) = MathF.SinCos((k + 0.5f) * MathF.Tau / HazeSides);
                if (-away > wide + 400 && cos * (eye.X - x) + sin * (eye.Y - y) < -0.25f * -away) continue;
                for (var row = 0; row < HazeRows; row++) Four(H(row, k), H(row, k + 1), H(row + 1, k + 1), H(row + 1, k));
            }
        }
    }

    // Three curtains of light, one behind the other, waving slowly: green at the foot, violet at the top
    private void Aurora(Town town, Camera camera, double time, float much)
    {
        var t = (float)(time % 86400);
        for (var curtain = 2; curtain >= 0; curtain--)
        {
            var foot = 0.30f + 0.17f * curtain;
            var span = 1.25f - 0.12f * curtain;
            Corner C(int x, int row)
            {
                var a = 2f * x / Folds - 1;
                var wave = 0.10f * MathF.Sin(a * 4.1f + t * 0.050f + curtain * 2) + 0.045f * MathF.Sin(a * 10.3f - t * 0.083f + curtain);
                var ray = 0.62f + 0.24f * MathF.Sin(a * 23 + t * 0.21f + curtain * 1.7f) + 0.16f * MathF.Sin(a * 41 - t * 0.33f);
                var breath = 0.75f + 0.25f * MathF.Sin(t * 0.07f + curtain * 2.1f + a * 2);
                var tall = (0.30f + 0.10f * ray) * (1 + 0.25f * MathF.Sin(a * 3 + curtain));
                var up = foot + 0.6f * wave + 0.10f * a * a + tall * (row switch { 0 => 0, 1 => 0.13f, 2 => 0.5f, _ => 1 });
                var colour = row switch { 0 => new Vector3(0.20f, 0.95f, 0.62f), 1 => new(0.34f, 1, 0.62f), 2 => new(0.24f, 0.72f, 0.80f), _ => new(0.55f, 0.32f, 0.92f) };
                if (town.Festive) colour = Vector3.Lerp(Vector3.Lerp(Noel[2 * (curtain % 2)], Noel[1 + 2 * (curtain % 2)], row / 2.2f), Noel[3 - 2 * (curtain % 2)], row > 2 ? 0.8f : 0);
                var light = row switch { 0 => 0, 1 => 0.62f, 2 => 0.30f, _ => 0f };
                return OnSky(town, camera, Direction(town.AuroraSide!.Value + a * span + wave, up), colour, much * light * ray * breath * MathF.Sqrt(MathF.Max(0, 1 - a * a)), 0.93f - 0.004f * (2 - curtain));
            }
            for (var row = 0; row < 3; row++)
                for (var x = 0; x < Folds; x++)
                    if (camera.Facing(town.Pin(camera.Eye, Direction(town.AuroraSide!.Value + (2f * x / Folds - 1) * span, foot + 0.2f)), 0.35f)) Four(C(x, row), C(x + 1, row), C(x + 1, row + 1), C(x, row + 1));
        }
    }

    // At Christmas red and green: a green curtain with a red top between two red ones
    private static readonly Vector3[] Noel = [new(1, 0.16f, 0.20f), new(0.95f, 0.22f, 0.30f), new(0.14f, 0.95f, 0.38f), new(0.26f, 0.92f, 0.44f)];

    // The second one of a double rainbow is wider, fainter, and has its colours the other way round
    private void Rainbow(Town town, Camera camera, float much, bool second)
    {
        ReadOnlySpan<Vector3> colours = [new(0.50f, 0.30f, 0.85f), new(0.35f, 0.40f, 0.95f), new(0.25f, 0.75f, 0.90f), new(0.35f, 0.90f, 0.40f), new(0.98f, 0.92f, 0.35f), new(1, 0.62f, 0.25f), new(0.98f, 0.28f, 0.25f), new(0.98f, 0.20f, 0.22f)];
        var middle = Direction(town.RainbowSide!.Value, -0.14f);
        var (right, up) = Frame(middle);
        var at = new Corner[8];
        var before = new Corner[8];
        for (var k = 0; k <= BowSides; k++)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI * k / BowSides);
            for (var i = 0; i < 8; i++)
            {
                var (s, c) = MathF.SinCos(second ? 0.875f + 0.0150f * i : 0.70f + 0.0105f * i);
                var way = middle * c + (right * cos + up * sin) * s;
                at[i] = OnSky(town, camera, way, colours[second ? 7 - i : i], much * (i is 0 or 7 ? 0 : second ? 0.17f : 0.30f) * Math.Clamp(way.Z * 5 + 0.3f, 0, 1), 0.90f);
            }
            if (k > 0) for (var i = 0; i < 7; i++) Four(before[i], before[i + 1], at[i + 1], at[i]);
            (at, before) = (before, at);
        }
    }

    // Something that falls around the camera: the same drops all the time, brought back to the other side of a box when they leave it
    // What falls or drifts is spread over the whole town: a dense part around the player, then a wider one and one as far as the town goes, each of which takes over where the one before
    // fades out. With the first alone it looked as if it only fell on the player. moved gets the box and its height, as all paths have to close in them; draw also gets how much is seen
    private static readonly (float Wide, float Tall, float Light)[] Rounds = [(1, 1, 1), (3, 1.8f, 0.85f), (8, 3, 0.65f)];
    private void Everywhere(Camera camera, int round, float many, int kind, float box, float tall, double time, Func<double, int, float, float, Vector3> moved, Action<int, Vector3, float, float> draw, Func<int, bool>? shown = null)
    {
        var (wide, high, light) = Rounds[round];
        var (b, h) = (box * wide, tall * high);
        var before = round > 0 ? box * Rounds[round - 1].Wide : 0;
        Falling(camera, (int)(many * FallMuch), kind + 1000 * round, b, h, time, (t, i) => moved(t, i, b, h), (i, at, far) =>
        {
            var seen = light * Math.Clamp((b * 0.55f - far) / (b * 0.18f), 0, 1) * (round > 0 ? Math.Clamp((far - before * 0.37f) / (before * 0.18f), 0, 1) : 1);
            if (seen > 0.02f) draw(i, at, far, seen);
        }, round > 0 ? 0.33f : 0.5f, shown);
    }

    private readonly Dictionary<int, Vector3[]> _spots = [];               // where each one starts, worked out once
    private void Falling(Camera camera, int many, int kind, float box, float tall, double time, Func<double, int, Vector3> moved, Action<int, Vector3, float> draw, float below = 0.5f, Func<int, bool>? shown = null)
    {
        if (!_spots.TryGetValue(kind, out var spots) || spots.Length < many)
        {
            float U(int i, int k) => Weather.Unit(Weather.Mix(i * 4 + k, kind));
            _spots[kind] = spots = [.. Enumerable.Range(0, Math.Max(many, 256)).Select(i => new Vector3(U(i, 0), U(i, 1), U(i, 2)))];
        }
        static float Wrap(float x, float size) => x - MathF.Floor(x / size) * size - size / 2;
        for (var i = 0; i < many; i++)
        {
            if (shown != null && !shown(i)) continue;
            var (gone, from) = (moved(time, i), Corners.Count);
            var at = spots[i] * new Vector3(box, box, tall) + gone;
            var off = new Vector3(Wrap(at.X - camera.Eye.X % box, box), Wrap(at.Y - camera.Eye.Y % box, box), Wrap(at.Z - camera.Eye.Z % tall, tall) + (0.5f - below) * tall);
            var far = Vector3.Dot(off, camera.Ahead);
            if (far < 60 || MathF.Abs(Vector3.Dot(off, camera.Right)) > far * camera.Wide * 1.15f + 20 || MathF.Abs(Vector3.Dot(off, camera.Up)) > far * camera.High * 1.15f + 60) continue;
            draw(i, camera.Eye + off, far);
            if (Corners.Count == from) continue;
            var by = gone - moved(time - Step, i);                        // the box may have closed in between
            Moved(from, new(by.X - box * MathF.Round(by.X / box), by.Y - box * MathF.Round(by.Y / box), by.Z - tall * MathF.Round(by.Z / tall)));
        }
    }

    private void Rain(Camera camera, double time, float much, Vector3 colour, int round, int room)
    {
        const float box = 1900, tall = 1100, speed = 1500;
        var most = Corners.Count + room;
        var slant = new Vector3(0.10f, 0.05f, -1);
        var many = Drops * 2.4f * much * (round == 0 ? 1 : 0.75f);
        var half = slant * (46 * (1 + 0.6f * round));                     // farther off a longer streak, or it is only a dot
        Everywhere(camera, round, many, 71, box, tall, time, (now, _, b, h) => new((float)(now * speed * 0.10 % b), (float)(now * speed * 0.05 % b), -(float)(now * speed % h)), (i, at, far, seen) =>
        {
            if (Corners.Count > most - 3) return;
            var wide = MathF.Max(1.1f, far * 0.0016f);                    // about one dot of the game's picture
            var light = 0.42f * seen * Math.Clamp((far - 60) / 80, 0, 1);
            Corners.AddRange([At(at - half, colour, 0), At(at + half - camera.Right * wide, colour, light), At(at + half + camera.Right * wide, colour, light)]);
        });
    }

    private void Snow(Camera camera, double time, float much, Vector3 colour, int round, int room)
    {
        const float box = 1500, tall = 900;
        var most = Corners.Count + room;
        Everywhere(camera, round, Flakes * 3.2f * much * (round == 0 ? 1 : 0.75f), 72, box, tall, time, (now, i, b, h) =>
        {
            var u = Weather.Unit(Weather.Mix(i, 73));
            var t = (float)(now % 36000);
            return new((float)(now * 22 % b) + 26 * MathF.Sin(t * (0.5f + u) + i), (float)(now * 9 % b) + 26 * MathF.Cos(t * (0.4f + 0.8f * u) + 2 * i), -(float)(now * (85 + 50 * u) % h));
        }, (i, at, far, seen) =>
        {
            if (Corners.Count > most - 6) return;
            var size = MathF.Max(2.0f + 1.6f * Weather.Unit(Weather.Mix(i, 74)), far * 0.0023f);
            var light = 0.85f * seen * Math.Clamp((far - 90) / 120, 0, 1);
            var (r, u) = (camera.Right * size, camera.Up * size);
            Four(At(at - r, colour, light * 0.55f), At(at + u, colour, light), At(at + r, colour, light * 0.55f), At(at - u, colour, light));
        });
    }
}
