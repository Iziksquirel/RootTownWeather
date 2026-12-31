namespace RootTownWeather;

/// <summary>The fireworks' sound: each burst booms and rolls away, and its sparks crackle as they go out. Some whistle on their way up. The bigger it is, the louder and deeper, and it comes from its side of the sky.</summary>
internal sealed class Crackle() : Speaker("fireworks")
{
    private volatile Town? _town;
    private volatile Air? _air;
    private volatile float _much = 1;

    protected override long Samples => long.MaxValue;
    protected override void Fill(long at, Span<short> into, Ear from, Ear to) => Pops.Fill(at, into, _town!, _air!, from, to, _much);
    /// <summary>time = the clock that the fireworks go by, much = how loud the player wants them.</summary>
    public void Hear(Town town, Air air, double time, Camera camera, float much)
    {
        (_town, _air, _much) = (town, air, much);
        if (much <= 0) return;
        Go(time, new(camera, 1));
    }
}

/// <summary>The sound itself, made from noise alone. A tone in it, even a falling one, sounds like a drum, and short bright echoes sound like metal.</summary>
public static class Pops
{
    private const int Rate = Chime.Rate, Sizes = 4, Kinds = 3;
    /// <summary>How long one goes on, how long after its flash it is heard at the latest, and the slowest and the fastest that one is played.</summary>
    public const double Lasts = 5.6, Latest = 0.65, Slowest = 0.86, Fastest = 1.16;
    private static readonly Lazy<float[][]> All = new(() => [.. Enumerable.Range(0, Sizes * Kinds).Select(Make)]);
    private static readonly Lazy<float[]> Rising = new(MakeRising);

    /// <summary>A bigger one is seen nearer, so it is heard a little sooner.</summary>
    public static double After(float big) => Latest - 0.35 * big;

    internal struct Random(ulong x)
    {
        public float Noise() { x ^= x << 13; x ^= x >> 7; x ^= x << 17; return (x >> 40) / (float)(1 << 23) - 1; }
        public float Next() => 0.5f + 0.5f * Noise();
    }
    private static float Pole(float hertz) => 1 - MathF.Exp(-MathF.Tau * hertz / Rate);

    /// <summary>The three sounds that are mixed, one for each kind: a deep boom, a sharp bang and far-off thunder. Each has: how high the first bang goes, how fast it is there, how long it stays and how loud it is; the same for the boom under it and for the rolling after it.</summary>
    private readonly record struct Voice(float High, float There, float Stays, float Loud, float Body, float BodyStays, float Rolls, float RollStays);
    private static readonly Voice[] Voices = [new(1500, 0.003f, 0.030f, 0.55f, 1.00f, 0.16f, 0.30f, 0.75f), new(3800, 0.0012f, 0.022f, 0.85f, 0.75f, 0.12f, 0.34f, 1.0f), new(650, 0.009f, 0.060f, 0.45f, 1.00f, 0.26f, 0.42f, 1.3f)];

    // A filter of two poles (Butterworth), low or high
    internal struct Filter(float hertz, bool high)
    {
        private readonly float _k = MathF.Tan(MathF.PI * hertz / Rate);
        private float _a, _b;
        public float Next(float x)
        {
            var h = 1 / (1 + 1.41421356f * _k + _k * _k);
            var up = (x - (1.41421356f + _k) * _a - _b) * h;
            var mid = _k * up + _a; _a = _k * up + mid;
            var low = _k * mid + _b; _b = _k * mid + low;
            return high ? up : low;
        }
    }
    // Noise between two pitches, always as loud as any other. Each part of the sound has its own: the same noise twice a moment apart rings like metal
    internal static float[] Band(ref Random random, int length, float low, float high)
    {
        var (up, down, sum) = (new Filter(high, false), new Filter(low, true), 0.0);
        for (var i = 0; i < Rate / 4; i++) down.Next(up.Next(random.Noise()));
        var band = new float[length];
        for (var i = 0; i < length; i++) { band[i] = down.Next(up.Next(random.Noise())); sum += band[i] * band[i]; }
        var even = 1 / (float)Math.Sqrt(sum / length + 1e-20);
        for (var i = 0; i < length; i++) band[i] *= even;
        return band;
    }

    private static float Peak(float big) => 0.55f + 0.45f * big;

    private static float[] Make(int which)
    {
        var (big, kind, voice) = (which / Kinds / (float)(Sizes - 1), which % Kinds, Voices[which % Kinds]);
        var random = new Random(Weather.Mix(which, 570));
        var length = (int)(Lasts * Rate);
        // the bang, the boom under it, the thump that is felt more than heard, and what rolls away after them
        var (bang, body, thump) = (Band(ref random, length, 120, voice.High * (1.25f - 0.4f * big)), Band(ref random, length, 70, 520 - 240 * big), Band(ref random, length, 32, 95));
        var (rolls, under, uneven) = (Band(ref random, length, 60, 650 - 250 * big), Band(ref random, length, 45, 260), Band(ref random, length, 0.3f, 5));
        var (sound, top) = (new float[length], 0f);
        static float Env(float t, float there, float stays) => (1 - MathF.Exp(-t / there)) * MathF.Exp(-t / stays);
        for (var i = 0; i < length; i++)
        {
            var t = (float)i / Rate;
            sound[i] = voice.Loud * bang[i] * Env(t, voice.There, voice.Stays * (0.7f + 0.6f * big)) + voice.Body * body[i] * Env(t, voice.There * 1.5f, voice.BodyStays * (0.55f + 0.9f * big))
                + 0.8f * big * thump[i] * Env(t, 0.012f, 0.30f * (0.6f + 0.7f * big))
                + voice.Rolls * (0.5f + 0.6f * big) * Math.Clamp(1 + 0.55f * uneven[i], 0.25f, 2.2f) * (rolls[i] * MathF.Exp(-t / 0.35f) + 0.8f * under[i]) * Env(t, 0.09f, voice.RollStays * (0.6f + 0.6f * big));
            top = MathF.Max(top, MathF.Abs(sound[i]));
        }
        // pressed together, as a bang is so much louder than all else that it would have to be quiet otherwise
        var loud = Peak(big);
        for (var i = 0; i < length; i++) sound[i] = loud * MathF.Tanh(3.5f * sound[i] / top);
        // the crackle: hundreds of tiny soft pops, thickest a little after the start, over a faint fizz. One kind of the smaller ones has none
        if (kind == 2 && big < 0.5f) { }
        else
        {
            var (from, lasts, fizz) = (0.45f + 0.3f * random.Next(), 1.3f + 1.1f * big, Band(ref random, length, 1500, 5500));
            for (var k = (int)(90 + 190 * big); k > 0; k--)
            {
                var place = (random.Next() + random.Next() + random.Next()) / 3;
                place = from + lasts * MathF.Pow(place, 1.25f);
                var die = 0.0006f + 0.0022f * random.Next() * random.Next();
                var (up, down) = (new Filter(2600 + 3800 * random.Next(), false), new Filter(700 + 900 * random.Next(), true));
                var strong = (0.013f + 0.072f * MathF.Pow(random.Next(), 3.2f)) * (0.5f + 0.6f * big) * 5.5f;
                for (int i = 0, at = (int)(place * Rate); i < die * 8 * Rate && at + i < length; i++) sound[at + i] += strong * down.Next(up.Next(random.Noise())) * MathF.Min(1, i / 8f) * MathF.Exp(-i / (die * Rate));
            }
            for (var i = 0; i < length; i++) { var s = MathF.Sin(MathF.PI * Math.Clamp(((float)i / Rate - from) / lasts, 0, 1)); sound[i] += 0.016f * fizz[i] * s * s; }
        }
        for (var i = 0; i < Rate / 5; i++) sound[length - 1 - i] *= i / (Rate / 5f);
        return sound;
    }

    // On the way up: air that hisses, with a thin whistle in it that sinks as the shell slows down
    private static float[] MakeRising()
    {
        var random = new Random(Weather.Mix(1, 571));
        var sound = new float[(int)(Sky.Rise * Rate)];
        var (low, band, turn, shake) = (0f, 0f, 0.0, 0f);
        for (var i = 0; i < sound.Length; i++)
        {
            var part = (float)i / sound.Length;
            var pitch = 3100 - 1300 * part;
            var f = 2 * MathF.Sin(MathF.PI * pitch / Rate);
            var high = random.Noise() - low - 0.22f * band;                // only what is near that pitch
            band += f * high; low += f * band;
            shake += (random.Noise() - shake) * Pole(18);
            turn += Math.Tau * pitch * (1 + 0.10f * shake) / Rate;
            sound[i] = (0.050f * band + 0.025f * (float)Math.Sin(turn)) * MathF.Min(1, part * 5) * MathF.Min(1, (1 - part) * 3.5f) * (1 - 0.45f * part);
        }
        return sound;
    }

    /// <summary>The samples from number at on (at / Rate = the fireworks' clock), left and right in turn.</summary>
    public static void Fill(long at, Span<short> into, Town town, Air air, Ear from, Ear to, float loudness = 1)
    {
        var many = into.Length / 2;
        var (now, sum) = ((double)at / Rate, new float[into.Length]);
        // Each is played a little faster or slower than the others, so none sounds quite like another
        void Add(float[] one, double begins, double speed, float much, System.Numerics.Vector3 way)
        {
            var place = new System.Numerics.Vector3(town.Middle, 300) + way * 20000;
            var ((left, right), (left2, right2)) = (from.Hears(place), to.Hears(place));
            var start = (long)Math.Ceiling(begins * Rate);
            for (var i = (int)Math.Clamp(start - at, 0, many); i < many; i++)
            {
                var where = (at + i - start) * speed;
                var k = (int)where;
                if (k + 1 >= one.Length) return;
                var (loud, part) = (much * (one[k] + (one[k + 1] - one[k]) * (float)(where - k)), (float)i / many);
                sum[2 * i] += loud * (left + (left2 - left) * part);
                sum[2 * i + 1] += loud * (right + (right2 - right) * part);
            }
        }
        // Where many overlap, all are turned down together for that moment, so nothing is cut off. Worked out every Fine samples of the clock, by how strong each still is then
        const int Fine = 64;
        var first = Math.DivRem(at, Fine, out var over) - (over < 0 ? 1 : 0);
        var (power, power2) = (new float[many / Fine + 3], new float[many / Fine + 3]);
        foreach (var shell in Sky.Shells(town, air, now - Lasts / Slowest - Latest, now + (double)many / Rate + Sky.Rise))
        {
            float U(int k) => Weather.Unit(Weather.Mix((long)(shell.Seed >> 8), 575 + k));
            var (size, begins, speed, much) = (Math.Min(Sizes - 1, (int)(shell.Big * Sizes)), shell.Bursts + After(shell.Big), Slowest + (Fastest - Slowest) * U(0), loudness * (0.85f + 0.15f * U(1)));
            Add(All.Value[size * Kinds + (int)(shell.Seed % Kinds)], begins, speed, much, shell.Way);
            if (U(2) < 0.4f) Add(Rising.Value, shell.Bursts - Sky.Rise + 0.1, 0.95 + 0.5 * U(3), loudness * (0.5f + 0.5f * U(4)), shell.Way);      // not all of them whistle
            var place = new System.Numerics.Vector3(town.Middle, 300) + shell.Way * 20000;
            var (side, side2) = (Side(from, place), Side(to, place));
            for (var k = 0; k < power.Length; k++)
            {
                var t = (float)((double)((first + k) * Fine) / Rate - begins);
                if (t < -0.02f) continue;
                var strong = much * Peak(size / (float)(Sizes - 1)) * (t < 0 ? 1 + t / 0.02f : 0.55f * MathF.Exp(-t / 0.30f) + 0.45f * MathF.Exp(-t / 1.0f));
                (power[k], power2[k]) = (power[k] + strong * strong * side, power2[k] + strong * strong * side2);
            }
        }
        static float Side(Ear ear, System.Numerics.Vector3 place) { var (l, r) = (ear with { Loud = 1 }).Hears(place); return MathF.Max(l, r) * MathF.Max(l, r); }
        static float Turned(float power) => 0.92f / MathF.Sqrt(MathF.Sqrt(1 + power * power));
        for (var i = 0; i < many; i++)
        {
            var (k, rest) = ((int)((at + i) / Fine - first), (float)((at + i) % Fine) / Fine);
            if (k < 0) (k, rest) = (0, 0);
            var part = (float)i / many;
            var (a, b) = (Turned(power[k]) + (Turned(power[k + 1]) - Turned(power[k])) * rest, Turned(power2[k]) + (Turned(power2[k + 1]) - Turned(power2[k])) * rest);
            var turned = a + (b - a) * part;
            for (var ear = 0; ear < 2; ear++)
            {
                var v = sum[2 * i + ear] * turned;
                var much = MathF.Abs(v);
                into[2 * i + ear] = (short)((much <= 0.8f ? v : MathF.CopySign(0.8f + 0.18f * MathF.Tanh((much - 0.8f) / 0.18f), v)) * 32767);
            }
        }
    }
}
