using System.Numerics;

namespace RootTownWeather;

// The clock on Mac Anu's clock tower, over the round relief. It shows the town's own time: both hands are at 12 when the noon bell rings.
public sealed partial class Sky
{
    /// <summary>The middle of the relief, on the side of the tower that looks over the square (towards +y).</summary>
    private static readonly Vector3 Dial = new(0, -6349, 1328);
    private const int DialSides = 24, ClockCorners = DialSides * (6 + 3 + 6 + 6 + 3) + 12 * 6 + 12 + 24 + 6;

    /// <summary>The town's time in hours, 0 to 24. A day and a night of 9 hours count as 24, noon is the middle of the day.</summary>
    public static double TownTime(double time) => ((Hour.At(time).SinceSunrise - Hour.Noon) / Hour.Whole * 24 + 12 + 24) % 24;

    private void Clock(Camera camera, double time, Air air)
    {
        var way = Dial - camera.Eye;
        var far = way.Length();
        if (camera.Eye.Y < Dial.Y + 20 || far < 60 || far > 16000 || !camera.Facing(way / far, 0.05f + 300 / far)) return;
        var hour = TownTime(time);
        var night = Math.Clamp(air.Dark, 0, 1);
        var bronze = air.Lit(new(0.30f, 0.23f, 0.14f), new(0.20f, 0.14f, 0.08f));
        var edge = air.Lit(new(0.62f, 0.50f, 0.28f), new(0.46f, 0.32f, 0.15f));
        var (heart, rim) = (air.Lit(new(0.88f, 0.84f, 0.73f), new(1.00f, 0.86f, 0.56f)), air.Lit(new(0.74f, 0.68f, 0.55f), new(0.82f, 0.56f, 0.27f)));
        var ink = air.Lit(new(0.13f, 0.10f, 0.08f), new(0.12f, 0.07f, 0.04f));
        // turn: 0 = up, going round like a clock does for someone who looks at it. Each layer a little nearer to the eye than the one below
        Corner C(double turn, float r, Vector3 colour, float a, int layer, float aside = 0)
        {
            var (s, c) = ((float)Math.Sin(turn), (float)Math.Cos(turn));
            var at = Dial + new Vector3(-(s * r + c * aside), 0, c * r - s * aside);
            return At(at + (camera.Eye - at) * (0.004f + 0.0006f * layer + 2 / far), colour, a);
        }
        void Ring(float from, float to, Vector3 inner, Vector3 outer, float a, float b, int layer)
        {
            for (var k = 0; k < DialSides; k++)
            {
                var (p, q) = (k * Math.Tau / DialSides, (k + 1) * Math.Tau / DialSides);
                if (from <= 0) Corners.AddRange([C(0, 0, inner, a, layer), C(p, to, outer, b, layer), C(q, to, outer, b, layer)]);
                else Four(C(p, from, inner, a, layer), C(p, to, outer, b, layer), C(q, to, outer, b, layer), C(q, from, inner, a, layer));
            }
        }
        if (night > 0.02f) Ring(0, 300, new(1, 0.74f, 0.38f), new(1, 0.62f, 0.28f), 0.26f * night, 0, 0);
        Ring(104, 128, bronze, edge, 1, 1, 1);
        Ring(0, 108, heart, rim, 1, 1, 2);
        Ring(100, 108, edge, bronze, 1, 1, 3);
        for (var k = 0; k < 12; k++)
        {
            var (turn, long_, wide) = (k * Math.Tau / 12, k % 3 == 0 ? 25f : 15f, k % 3 == 0 ? 5f : 3f);
            Four(C(turn, 95 - long_, ink, 1, 4, -wide), C(turn, 95, ink, 1, 4, -wide), C(turn, 95, ink, 1, 4, wide), C(turn, 95 - long_, ink, 1, 4, wide));
        }
        void Hand(double turn, float length, float wide, int layer) => Four(C(turn, -14, ink, 1, layer), C(turn, length * 0.3f, ink, 1, layer, wide), C(turn, length, ink, 1, layer), C(turn, length * 0.3f, ink, 1, layer, -wide));
        Hand(hour / 12 * Math.Tau, 58, 9, 5);
        Hand(hour % 1 * Math.Tau, 88, 6, 6);
        for (var k = 0; k < 8; k++) Corners.AddRange([C(0, 0, edge, 1, 7), C(k * Math.Tau / 8, 8, edge, 1, 7), C((k + 1) * Math.Tau / 8, 8, edge, 1, 7)]);
    }
}
