namespace RootTownWeather;

/// <summary>The thunder of the storm between Dun Loireag and Fort Ouph: each bolt that can be seen is followed by a low, soft rumble, later the further off it is, and from the side where it was.</summary>
internal sealed class Rumble() : Speaker("thunder")
{
    protected override long Samples => long.MaxValue;
    protected override void Fill(long at, Span<short> into, Ear from, Ear to) => Roll.Fill(at, into, from, to, _strikes);
    private volatile Func<double, double, IEnumerable<(double At, float Far, ulong Seed, System.Numerics.Vector3 Place)>> _strikes = Sky.Strikes;
    /// <summary>time = the clock that the lightning goes by; loud = 0 to 1, times how loud the player wants it.</summary>
    public void Hear(double time, Camera camera, float loud, Func<double, double, IEnumerable<(double At, float Far, ulong Seed, System.Numerics.Vector3 Place)>>? strikes = null) { if (loud <= 0) return; _strikes = strikes ?? Sky.Strikes; Go(time, new(camera, loud)); }
}

/// <summary>The sound itself, made from noise.</summary>
public static class Roll
{
    private const int Rate = Chime.Rate, Kinds = 6;
    /// <summary>How long one goes on, and how long after its flash the nearest and the furthest are heard.</summary>
    public const double Lasts = 7, Soonest = 1.2, Latest = 4.2;
    private const float Peak = 0.26f;
    private static readonly Lazy<float[][]> All = new(() => [.. Enumerable.Range(0, Kinds).Select(Make)]);

    // The further off, the duller: only the lowest tones come that far. Kind 0 and 1 are near, 4 and 5 far
    private static float[] Make(int kind)
    {
        var sound = new float[(int)(Lasts * Rate)];
        var far = kind / 2 / 2f;
        // it rolls: some swells one after the other, the first the strongest when it is near
        var swells = Enumerable.Range(0, 6).Select(k => (At: k == 0 ? 0.12f + 0.35f * far : 0.35f + 4.2f * Weather.Unit(Weather.Mix(kind, 200 + k)), Strong: k == 0 ? 1 - 0.4f * far : 0.25f + 0.45f * Weather.Unit(Weather.Mix(kind, 210 + k)), Rise: 0.05f + 0.25f * far + (k == 0 ? 0 : 0.20f), Fall: 0.55f + 0.9f * Weather.Unit(Weather.Mix(kind, 220 + k)))).ToArray();
        var x = Weather.Mix(kind, 230);
        var (low, mid, deep, slow) = (0f, 0f, 0f, 0f);
        var cut = 1 - MathF.Exp(-MathF.Tau * (330 - 190 * far) / Rate);
        var floor = 1 - MathF.Exp(-MathF.Tau * 38 / Rate);
        for (var i = 0; i < sound.Length; i++)
        {
            x ^= x << 13; x ^= x >> 7; x ^= x << 17;                      // noise
            var noise = (x >> 40) / (float)(1 << 23) - 1;
            low += (noise - low) * cut; mid += (low - mid) * cut; deep += (mid - deep) * cut * 1.6f;
            slow += (deep - slow) * floor;                                // nothing below what speakers can do
            var t = (float)i / Rate;
            var much = 0f;
            foreach (var s in swells) if (t > s.At) { var k = t - s.At; much += s.Strong * (1 - MathF.Exp(-k / s.Rise)) * MathF.Exp(-k / s.Fall); }
            sound[i] = (deep - slow) * much * MathF.Min(1, (sound.Length - i) / (Rate * 1.5f));
        }
        var most = sound.Max(MathF.Abs);
        for (var i = 0; i < sound.Length; i++) sound[i] *= Peak / most;
        return sound;
    }

    /// <summary>The samples from number at on (at / Rate = the lightning's clock), left and right in turn.</summary>
    public static void Fill(long at, Span<short> into, Ear from, Ear to, Func<double, double, IEnumerable<(double At, float Far, ulong Seed, System.Numerics.Vector3 Place)>>? strikes = null)
    {
        var many = into.Length / 2;
        var (now, sum) = ((double)at / Rate, new float[into.Length]);
        foreach (var (flash, far, seed, place) in (strikes ?? Sky.Strikes)(now - Lasts - Latest, now + (double)many / Rate))
        {
            var start = (long)((flash + Soonest + (Latest - Soonest) * far) * Rate);
            var one = All.Value[Math.Min(2, (int)(far * 3)) * 2 + (int)(seed % 2)];
            var strong = 1 - 0.65f * far;
            var ((left, right), (left2, right2)) = (from.Hears(place), to.Hears(place));
            for (var i = (int)Math.Clamp(start - at, 0, many); i < many && at + i - start < one.Length; i++)
            {
                var (loud, part) = (strong * one[at + i - start], (float)i / many);
                sum[2 * i] += loud * (left + (left2 - left) * part);
                sum[2 * i + 1] += loud * (right + (right2 - right) * part);
            }
        }
        for (var i = 0; i < into.Length; i++) into[i] = (short)((MathF.Abs(sum[i]) <= 0.6f ? sum[i] : MathF.CopySign(0.6f + 0.38f * MathF.Tanh((MathF.Abs(sum[i]) - 0.6f) / 0.38f), sum[i])) * 32767);
    }
}
