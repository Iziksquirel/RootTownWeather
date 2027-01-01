using System.Numerics;

namespace RootTownWeather;

// The clock on Mac Anu's clock tower, only its two hands, on the game's own round gear. They show the town's own time: both are at 12 when the noon bell rings.
public sealed partial class Sky
{
    /// <summary>The middle of the relief, on the side of the tower that looks over the square (towards +y).</summary>
    private static readonly Vector3 Dial = new(0, -6349, 1328);
    private const int ClockCorners = 2 * 18 + 2 * 24;

    /// <summary>The town's time in hours, 0 to 24. A day and a night of 3 hours count as 24, noon is the middle of the day.</summary>
    public static double TownTime(double time) => ((Hour.At(time).SinceSunrise - Hour.Noon) / Hour.Whole * 24 + 12 + 24) % 24;

    private void Clock(Camera camera, double time, Air air)
    {
        var way = Dial - camera.Eye;
        var far = way.Length();
        if (camera.Eye.Y < Dial.Y + 20 || far < 60 || far > 16000 || !camera.Facing(way / far, 0.05f + 300 / far)) return;
        var hour = TownTime(time);
        // Dark iron, forged like the gear: plain tapering bars with a ridge along the middle. The side of it that looks up to the light is a dull grey,
        // the other nearly black, so that a hand can be read on the gear's pale middle as well as on its dark rim
        var (dull, black) = (air.Lit(new(0.35f, 0.34f, 0.33f), new(0.26f, 0.27f, 0.30f)), air.Lit(new(0.10f, 0.095f, 0.09f), new(0.050f, 0.053f, 0.063f)));
        // turn: 0 = up, going round like a clock does for someone who looks at it. Each layer a little nearer to the eye than the one below
        Corner C(double turn, float r, Vector3 colour, float a, int layer, float aside = 0)
        {
            var (s, c) = ((float)Math.Sin(turn), (float)Math.Cos(turn));
            var at = Dial + new Vector3(-(s * r + c * aside), 0, c * r - s * aside);
            return At(at + (camera.Eye - at) * (0.004f + 0.0006f * layer + 2 / far), colour, a);
        }
        void Hand(double turn, float length, float wide, int layer)
        {
            for (var side = -1; side <= 1; side += 2)
            {
                // how much this side looks up and to the left, where the light comes from
                var (sin, cos) = ((float)Math.Sin(turn), (float)Math.Cos(turn));
                var lit = 0.5f + 0.5f * side * (-0.45f * cos - 0.89f * sin);
                var iron = Vector3.Lerp(black, dull, lit);
                var (from, to) = (side * wide, side * wide * 0.55f);
                Four(C(turn, -20, iron, 1, layer), C(turn, -20, iron, 1, layer, from), C(turn, length - 9, iron, 1, layer, to), C(turn, length - 9, iron, 1, layer));
                Corners.AddRange([C(turn, length - 9, iron, 1, layer), C(turn, length - 9, iron, 1, layer, to), C(turn, length, iron, 1, layer)]);
            }
        }
        Hand(hour / 12 * Math.Tau, 58, 8, 1);
        Hand(hour % 1 * Math.Tau, 92, 5.5f, 2);
        void Hub(float r, Vector3 colour, int layer) { for (var k = 0; k < 8; k++) Corners.AddRange([C(0, 0, colour, 1, layer), C(k * Math.Tau / 8, r, colour, 1, layer), C((k + 1) * Math.Tau / 8, r, colour, 1, layer)]); }
        Hub(9.5f, black, 3);
        Hub(5, Vector3.Lerp(black, dull, 0.7f), 4);
    }
}
