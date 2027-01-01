using System.Numerics;

namespace RootTownWeather;

// The Milky Way over Fort Ouph and Dun Loireag: a band of many colours from one side of the sky to the other, brightest low over the one end, with dark lanes in it and countless small stars
public sealed partial class Sky
{
    private const int MilkyAlong = 90, MilkyAcross = 10, MilkyStars = 1600, MilkyCorners = 8190;
    private const float MilkyFrom = -0.55f, MilkyTo = 2.75f, MilkyWide = 0.27f;

    // The heart of it, the way along the band from there, and across it
    private static readonly Vector3 MilkyHeart = Direction(1.20f, 0.30f);
    private static readonly Vector3 MilkyOn = Vector3.Normalize(Direction(2.55f, 1.10f) - MilkyHeart * Vector3.Dot(Direction(2.55f, 1.10f), MilkyHeart));
    private static readonly Vector3 MilkySide = Vector3.Cross(MilkyHeart, MilkyOn);

    private static readonly Vector3[] MilkyColours = [new(1, 0.70f, 0.46f), new(1, 0.42f, 0.62f), new(0.70f, 0.40f, 1), new(0.34f, 0.52f, 1), new(0.26f, 0.88f, 0.86f), new(0.52f, 0.48f, 1), new(0.95f, 0.45f, 0.85f), new(0.36f, 0.56f, 1)];

    private static Vector3 MilkyAt(float along, float across)
    {
        var (s, c) = MathF.SinCos(along);
        var (t, d) = MathF.SinCos(across + 0.035f * MathF.Sin(along * 3.1f + 1));
        return (MilkyHeart * c + MilkyOn * s) * d + MilkySide * t;
    }

    // How bright it is there, 0 to about 1, and what colour
    private static (float Light, Vector3 Colour) MilkyGlow(float along, float across)
    {
        var heart = MathF.Exp(-along * along / 0.16f);
        var wide = 0.070f + 0.040f * heart;
        var clouds = 0.45f * Noise(new Vector3(along * 8, across * 22, 3)) + 0.55f * Noise(new Vector3(along * 21, across * 48, 11));
        var body = MathF.Exp(-across * across / (2 * wide * wide)) * (0.60f + 0.40f * heart) * (0.55f + 0.85f * clouds);
        // the dark lanes run a little beside the middle and split the band near its heart
        var lane = across - 0.008f - 0.022f * MathF.Sin(along * 5.3f) - 0.05f * (Noise(new Vector3(along * 9, 5, 0)) - 0.5f);
        var dark = MathF.Exp(-lane * lane / 0.00045f) * Math.Clamp(0.25f + 1.1f * Noise(new Vector3(along * 6, across * 9, 21)), 0, 1) * Math.Clamp(1.5f - MathF.Abs(along) * 0.7f, 0, 1);
        var ends = Math.Clamp((along - MilkyFrom) / 0.35f, 0, 1) * Math.Clamp((MilkyTo - along) / 0.7f, 0, 1);
        // gold at its heart, then rose, violet, blue and sea green along it, blue again at the far end; the colours run into each other in big soft clouds, with a few small pink ones
        var drift = along + 0.9f * (Noise(new Vector3(along * 5, across * 14, 40)) - 0.5f) + 1.6f * across;
        var step = Math.Clamp((MathF.Abs(drift) - 0.10f) / 0.42f, 0, MilkyColours.Length - 1.001f);
        var colour = Vector3.Lerp(MilkyColours[(int)step], MilkyColours[(int)step + 1], step % 1);
        var rose = Math.Clamp(Noise(new Vector3(along * 13, across * 24, 60)) * 3.2f - 1.9f, 0, 1);
        colour = Vector3.Lerp(colour, new(1, 0.28f, 0.60f), rose * 0.75f);
        colour = Vector3.Lerp(colour, new(1, 0.95f, 0.95f), Math.Clamp(body * 0.30f - 0.10f, 0, 0.15f));
        return (body * (1 - 0.80f * dark) * ends, colour);
    }

    private static readonly Lazy<(Vector3 Way, float Light, Vector3 Colour)[,]> MilkyBand = new(() =>
    {
        var band = new (Vector3, float, Vector3)[MilkyAlong + 1, MilkyAcross + 1];
        for (var x = 0; x <= MilkyAlong; x++)
            for (var y = 0; y <= MilkyAcross; y++)
            {
                var (along, across) = (MilkyFrom + (MilkyTo - MilkyFrom) * x / MilkyAlong, MilkyWide * (2f * y / MilkyAcross - 1));
                var (light, colour) = MilkyGlow(along, across);
                band[x, y] = (MilkyAt(along, across), y is 0 or MilkyAcross ? 0 : light, colour);
            }
        return band;
    });

    // The small stars stand closest where the band is bright
    private static readonly Lazy<(Vector3 Way, float Size, float Light, Vector3 Colour)[]> MilkyDust = new(() =>
    {
        var all = new List<(Vector3, float, float, Vector3)>();
        for (var i = 0; all.Count < MilkyStars; i++)
        {
            float U(int k) => Weather.Unit(Weather.Mix(i, k));
            var (along, across) = (MilkyFrom + (MilkyTo - MilkyFrom) * U(301), MilkyWide * 1.1f * (2 * U(302) - 1));
            var (light, colour) = MilkyGlow(along, across);
            if (U(303) > 0.04f + 1.5f * light) continue;
            var much = U(304);
            all.Add((MilkyAt(along, across), 14 + 12 * much * much, 0.45f + 0.55f * much * much, Vector3.Lerp(Vector3.One, colour, 0.35f + 0.5f * U(305))));
        }
        return [.. all];
    });

    private void MilkyWay(Town town, Camera camera, double time, float much, int room)
    {
        var (from, band) = (Corners.Count, MilkyBand.Value);
        room = Math.Min(room, MilkyCorners) - 6;
        Corner C(int x, int y)
        {
            var (way, light, colour) = band[x, y];
            return OnSky(town, camera, way, colour, much * 0.90f * light * Math.Clamp((way.Z - town.Low) * 9, 0, 1), 0.94f);
        }
        for (var x = 0; x < MilkyAlong; x++)
            for (var y = 0; y < MilkyAcross && Corners.Count - from <= room; y++)
                if (band[x, y].Way.Z > town.Low - 0.03f && band[x, y].Light + band[x + 1, y].Light + band[x, y + 1].Light + band[x + 1, y + 1].Light > 0.04f && camera.Facing(town.Pin(camera.Eye, band[x, y].Way), 0.06f)) Four(C(x, y), C(x + 1, y), C(x + 1, y + 1), C(x, y + 1));
        var dust = MilkyDust.Value;
        for (var i = 0; i < dust.Length && Corners.Count - from <= room; i++)
        {
            var (at, size, light, colour) = dust[i];
            if (at.Z < town.Low) continue;
            var way = town.Pin(camera.Eye, at);
            if (camera.Facing(way)) Dot(town, camera, way, size, colour, much * light * (0.85f + 0.15f * (float)Math.Sin(time * (0.5 + i % 7 * 0.2) % Math.Tau + i)) * Math.Clamp((at.Z - town.Low) * 9, 0, 1) * _ownSky, 0.935f);
        }
    }
}
