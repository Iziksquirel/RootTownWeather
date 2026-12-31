namespace RootTownWeather;

/// <summary>The rain: heard all around the player while it rains or storms in a root town. It comes and goes with the rain that is seen.</summary>
internal sealed class Rain() : Speaker("rain")
{
    protected override long Samples => long.MaxValue;
    protected override void Fill(long at, Span<short> into, Ear from, Ear to) => Patter.Fill(at, into, from.Loud, to.Loud);
    /// <summary>time = the world's clock, loud = 0 to 1 for as much rain as there is, times how loud the player wants it.</summary>
    public void Hear(double time, Camera camera, float loud) { if (loud > 0.005f) Go(time, new(camera, loud)); }
}

/// <summary>The sound itself, made from noise alone: the even rush of thousands of drops far off, single ones that tick nearby, and some heavy ones that plop on the ground. Each ear has its own, so it is all around.</summary>
public static class Patter
{
    private const int Rate = Chime.Rate;
    // The two are played round and round. As they aren't equally long, together they don't repeat for minutes
    private const int RushLasts = 17, DropsLast = 23;
    /// <summary>How loud the whole is on average, of 1. The game's music is about as loud at half its volume.</summary>
    public const float Level = 0.085f;
    private static readonly Lazy<float[][]> Rush = new(() => [MakeRush(0), MakeRush(1)]);
    private static readonly Lazy<float[][]> Drops = new(MakeDrops);

    /// <summary>How much of it there is to hear in a town: a storm's is heavier, and in Fort Ouph, high above the clouds, it is only a murmur from below.</summary>
    public static float Much(Town town, Air air) => (air.One(Look.Rain) + 1.3f * air.One(Look.Storm)) * (Weather.Over(town) ? 0.35f : 1);

    private static float[] MakeRush(int ear)
    {
        var random = new Pops.Random(Weather.Mix(ear, 610));
        var (length, over) = (RushLasts * Rate, Rate);
        var (low, mid, high, slow) = (Pops.Band(ref random, length + over, 180, 800), Pops.Band(ref random, length + over, 700, 3000), Pops.Band(ref random, length + over, 2500, 8500), Pops.Band(ref random, length + over, 0.08f, 0.6f));
        var all = new float[length + over];
        for (var i = 0; i < all.Length; i++) all[i] = Level * (0.42f * low[i] + 0.55f * mid[i] + 0.42f * high[i]) * Math.Clamp(1 + 0.13f * slow[i], 0.6f, 1.4f);
        return Round(all, length, over);
    }

    // Its end goes over into its start, both as loud together as one alone
    private static float[] Round(float[] all, int length, int over)
    {
        for (var i = 0; i < over; i++) { var (s, c) = MathF.SinCos(MathF.PI / 2 * i / over); all[i] = all[i] * s + all[length + i] * c; }
        return all[..length];
    }

    private static float[][] MakeDrops()
    {
        var random = new Pops.Random(Weather.Mix(2, 610));
        var length = DropsLast * Rate;
        float[] left = new float[length], right = new float[length];
        void Add(int from, int many, Func<int, float> one, float side)
        {
            var (l, r) = (MathF.Sqrt(1 - side), MathF.Sqrt(1 + side));
            for (var i = 0; i < many; i++) { var (v, k) = (one(i), (from + i) % length); left[k] += v * l; right[k] += v * r; }      // the last ones go on at the start
        }
        for (var k = 0; k < DropsLast * 260; k++)
        {
            // most are faint, few are near
            var (die, strong, from, side) = (0.0009f + 0.003f * random.Next() * random.Next(), Level * (0.25f + 2.6f * MathF.Pow(random.Next(), 5)), (int)(random.Next() * (length - 1)), 1.7f * random.Next() - 0.85f);
            var (up, down) = (new Pops.Filter(2600 + 5200 * random.Next(), false), new Pops.Filter(900 + 1500 * random.Next(), true));
            Add(from, (int)(die * 7 * Rate), i => strong * 2.4f * down.Next(up.Next(random.Noise())) * MathF.Min(1, i / 12f) * MathF.Exp(-i / (die * Rate)), side);
        }
        for (var k = 0; k < DropsLast * 16; k++)
        {
            var (die, strong, from, side) = (0.006f + 0.010f * random.Next(), Level * (0.4f + 1.5f * MathF.Pow(random.Next(), 3)), (int)(random.Next() * (length - 1)), 1.7f * random.Next() - 0.85f);
            var (up, down) = (new Pops.Filter(700 + 900 * random.Next(), false), new Pops.Filter(260 + 200 * random.Next(), true));
            Add(from, (int)(die * 7 * Rate), i => strong * 3 * down.Next(up.Next(random.Noise())) * MathF.Min(1, i / 40f) * MathF.Exp(-i / (die * Rate)), side);
        }
        return [left, right];
    }

    /// <summary>The samples from number at on, left and right in turn, going from one loudness to the other.</summary>
    public static void Fill(long at, Span<short> into, float from, float to)
    {
        var many = into.Length / 2;
        for (var ear = 0; ear < 2; ear++)
        {
            var (rush, drops) = (Rush.Value[ear], Drops.Value[ear]);
            var (a, b) = ((int)(at % rush.Length), (int)(at % drops.Length));
            for (var i = 0; i < many; i++)
            {
                var v = (rush[a] + drops[b]) * (from + (to - from) * i / many);
                into[2 * i + ear] = (short)((MathF.Abs(v) <= 0.6f ? v : MathF.CopySign(0.6f + 0.35f * MathF.Tanh((MathF.Abs(v) - 0.6f) / 0.35f), v)) * 32767);
                if (++a == rush.Length) a = 0;
                if (++b == drops.Length) b = 0;
            }
        }
    }
}
