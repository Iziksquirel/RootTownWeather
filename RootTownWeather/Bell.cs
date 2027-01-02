using System.Numerics;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace RootTownWeather;

/// <summary>The clock tower of Mac Anu strikes every six hours of the town's time: twelve at noon and at midnight, six at six. It is heard over the music in the whole town, louder near the tower and from its side.</summary>
internal sealed class Bell() : Speaker("Mac Anu's bell")
{
    private volatile int _strokes = 12;

    protected override long Samples => Chime.Samples(_strokes);
    protected override float Volume(XElement? settings) => Chime.OverMusic(settings);
    protected override void Fill(long at, Span<short> into, Ear from, Ear to) => Chime.Fill(at, into, Sky.Tower, from, to, _strokes);
    public void Hear(Hour hour, Camera camera, float much = 1)
    {
        if (much <= 0) return;
        var (strokes, since) = Chime.Strike(hour);
        if (since >= Chime.Seconds(strokes)) return;
        _strokes = strokes;
        Go(since, new(camera, much * Chime.Loud(Vector3.Distance(camera.Eye, Sky.Tower))));
    }
}

/// <summary>Where the player hears from: the camera's place, what is to its right, and how loud things are.</summary>
public sealed record Ear(Vector3 At, Vector2 Right, float Loud)
{
    private const float Most = 0.85f, Close = 900;            // the ear on the far side still hears some, and right at the source it is all around

    public Ear(Camera camera, float loud) : this(camera.Eye, Level(camera.Right), loud) { }
    private static Vector2 Level(Vector3 way) => new Vector2(way.X, way.Y) is var flat && flat.Length() > 0.01f ? Vector2.Normalize(flat) : Vector2.Zero;

    /// <summary>A part of the way to the other one, so nothing jumps when the player turns or moves.</summary>
    public Ear Toward(Ear to, float part, bool here) => new(Vector3.Lerp(At, to.At, part), Vector2.Lerp(Right, to.Right, part), Loud + ((here ? to.Loud : 0) - Loud) * part);
    public Ear Times(float volume) => this with { Loud = Loud * volume };

    /// <summary>How loud something at this place is on the left and on the right; both together are always the same.</summary>
    public (float Left, float Right) Hears(Vector3 place)
    {
        var way = new Vector2(place.X - At.X, place.Y - At.Y);
        var side = Math.Clamp(Vector2.Dot(way, Right) / MathF.Max(Close, way.Length()), -1, 1) * Most;
        return (Loud * MathF.Sqrt(1 - side), Loud * MathF.Sqrt(1 + side));
    }
}

/// <summary>Plays a sound that is made here, so no sound of the game is used. It plays next to the game's own sounds and never stops one of them; it is as loud as the game's settings
/// want effects to be, and fades out when the player leaves.</summary>
internal abstract unsafe partial class Speaker(string name) : IDisposable
{
    private const int Buffers = 4, Part = Chime.Rate / 20;
    private readonly object _one = new();
    private volatile Ear? _ear;
    private long _heard;
    private double _from;
    private bool _plays;
    private volatile bool _off;
    private double _failedAt = double.NegativeInfinity;

    /// <summary>How many samples there are in all.</summary>
    protected abstract long Samples { get; }
    /// <summary>The samples from number at on, left and right in turn, going from one way of hearing to the other.</summary>
    protected abstract void Fill(long at, Span<short> into, Ear from, Ear to);

    /// <summary>How loud it is by the game's settings, 0 to 1.</summary>
    protected virtual float Volume(XElement? settings) => Chime.Volume(settings);

    /// <summary>Called with every picture while it is to be heard: where in the sound we are, in seconds, and how it is heard.</summary>
    protected void Go(double since, Ear ear)
    {
        _ear = ear;
        Volatile.Write(ref _heard, Environment.TickCount64);
        lock (_one)
        {
            if (_plays || _off || Environment.TickCount64 / 1000.0 - _failedAt < 60) return;
            (_plays, _from) = (true, since);
            new Thread(Play) { IsBackground = true, Name = name }.Start();
        }
    }

    private void Play()
    {
        nint device = 0;
        Header* headers = null;
        short* sound = null;
        var failed = true;
        try
        {
            var volume = Volume();
            var format = stackalloc byte[18];
            *(Format*)format = new() { Tag = 1, Channels = 2, Rate = Chime.Rate, Bytes = Chime.Rate * 4, Align = 4, Bits = 16 };
            if (volume <= 0 || waveOutOpen(&device, uint.MaxValue, format, 0, 0, 0) != 0) { device = 0; return; }
            headers = (Header*)NativeMemory.AllocZeroed(Buffers, (nuint)sizeof(Header));
            sound = (short*)NativeMemory.AllocZeroed(Buffers * Part, 4);
            for (var i = 0; i < Buffers; i++)
            {
                headers[i].Data = (nint)(sound + i * Part * 2);
                headers[i].Length = Part * 4;
                if (waveOutPrepareHeader(device, headers + i, (uint)sizeof(Header)) != 0) return;
                headers[i].Flags |= Done;
            }
            var at = (long)(_from * Chime.Rate);
            var ear = _ear! with { Loud = 0 };
            var (wroteAt, asked) = (Environment.TickCount64, Environment.TickCount64);
            while (at < Samples && !_off)
            {
                if (Environment.TickCount64 - asked > 3000) (volume, asked) = (Volume(), Environment.TickCount64);       // it may be turned down meanwhile
                var wrote = false;
                for (var i = 0; i < Buffers; i++)
                {
                    if ((Volatile.Read(ref headers[i].Flags) & Done) == 0) continue;
                    var here = Environment.TickCount64 - Volatile.Read(ref _heard) < 500;
                    if (!here && ear.Loud < 0.001f && at > (long)(_from * Chime.Rate)) { failed = false; return; }
                    var next = ear.Toward(_ear!, 0.3f, here);       // no jumps when the player turns up, moves or leaves
                    Fill(at, new Span<short>(sound + i * Part * 2, Part * 2), ear.Times(volume), next.Times(volume));
                    (ear, at, wrote) = (next, at + Part, true);
                    headers[i].Flags &= ~Done;
                    if (waveOutWrite(device, headers + i, (uint)sizeof(Header)) != 0) return;
                }
                if (wrote) wroteAt = Environment.TickCount64;
                else if (Environment.TickCount64 - wroteAt > 5000) return;      // the speakers are gone
                else Thread.Sleep(10);
            }
            Thread.Sleep(250);
            failed = false;
        }
        catch (Exception) { }                    // a sound is not worth an error
        finally
        {
            var closed = true;
            if (device != 0)
                try
                {
                    waveOutReset(device);
                    if (headers != null) for (var i = 0; i < Buffers; i++) waveOutUnprepareHeader(device, headers + i, (uint)sizeof(Header));
                    closed = waveOutClose(device) == 0;
                }
                catch (Exception) { closed = false; }
            if (closed) { NativeMemory.Free(headers); NativeMemory.Free(sound); }       // else the system may still read them
            lock (_one)
            {
                _plays = false;
                if (failed) _failedAt = Environment.TickCount64 / 1000.0;
                Monitor.PulseAll(_one);
            }
        }
    }

    public void Dispose()
    {
        lock (_one)
        {
            _off = true;
            if (_plays) Monitor.Wait(_one, 1000);          // its code must not be running when the addon is taken out
        }
    }

    // The game keeps its sound settings in a file next to its program
    private float Volume()
    {
        try
        {
            var exe = Environment.ProcessPath;
            var root = Path.GetDirectoryName(Path.GetDirectoryName(exe));
            if (root == null) return 1;
            var file = Path.Combine(root, "Settings", exe!.Contains("PTR", StringComparison.OrdinalIgnoreCase) ? "PTR" : "Public", "settings.xml");
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Volume(XDocument.Load(stream).Root);
        }
        catch (Exception) { return 1; }
    }

    private const uint Done = 1;
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Format { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, More; }
    [StructLayout(LayoutKind.Sequential)] private struct Header { public nint Data; public uint Length, Recorded; public nint User; public uint Flags, Loops; public nint Next, Reserved; }
    [LibraryImport("winmm.dll")] private static partial uint waveOutOpen(nint* device, uint which, byte* format, nint callback, nint instance, uint flags);
    [LibraryImport("winmm.dll")] private static partial uint waveOutPrepareHeader(nint device, Header* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutUnprepareHeader(nint device, Header* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutWrite(nint device, Header* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutReset(nint device);
    [LibraryImport("winmm.dll")] private static partial uint waveOutClose(nint device);
}

/// <summary>The sound itself: strokes of a big bell.</summary>
public static class Chime
{
    public const int Rate = 44100;
    public const double Apart = 2.4, Rings = 7, Quarter = Hour.Whole / 4;
    private const float Peak = 1.45f;                         // over 1 on purpose: Soft rounds the first moment of a stroke off, so the rest of it can be louder
    public static double Seconds(int strokes) => (strokes - 1) * Apart + Rings;
    public static long Samples(int strokes) => (long)(Seconds(strokes) * Rate);
    private static readonly Lazy<float[]> One = new(Stroke);

    /// <summary>The last strike of the clock: how many strokes, and how many seconds ago it began. A quarter of the town's day is six of its hours.</summary>
    public static (int Strokes, double Since) Strike(Hour hour)
    {
        var since = (hour.SinceSunrise - Hour.Noon + Hour.Whole) % Hour.Whole;                         // since noon
        return ((int)(since / Quarter) % 2 == 0 ? 12 : 6, since % Quarter);
    }

    /// <summary>1 at the tower; at the far end of the town a little more than half, still over the music.</summary>
    public static float Loud(float far) => 0.5f + 0.5f * MathF.Exp(-Math.Max(0, far - 600) / 5000);

    /// <summary>As loud as the effects, but not less than the music is set, or that would cover it. Off when the effects are off.</summary>
    public static float OverMusic(XElement? settings)
    {
        var effects = Volume(settings);
        return effects > 0 && float.TryParse(settings?.Element("bgm_volume")?.Value, System.Globalization.CultureInfo.InvariantCulture, out var music) ? Math.Clamp(music, effects, 1) : effects;
    }

    // Straight up to a half, then ever flatter, and never over 1
    private static float Soft(float x) => MathF.Abs(x) <= 0.5f ? x : MathF.Sign(x) * (0.5f + 0.5f * MathF.Tanh((MathF.Abs(x) - 0.5f) / 0.5f));

    public static float Volume(XElement? settings)
    {
        if (settings?.Element("mute")?.Value.Trim() == "true") return 0;
        return float.TryParse(settings?.Element("se_volume")?.Value, System.Globalization.CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, 0, 1) : 1;
    }

    // The tones of a church bell: hum, prime, minor third, fifth, octave and above; the high ones die away first
    private static float[] Stroke()
    {
        var sound = new float[(int)(Rings * Rate)];
        foreach (var (tone, part, fade) in new[] { (0.5f, 0.55f, 0.42f), (1f, 0.75f, 0.75f), (1.004f, 0.35f, 0.7f), (1.19f, 0.70f, 0.85f), (1.5f, 0.28f, 1.3f), (2f, 1f, 1.25f), (2.006f, 0.4f, 1.2f), (2.52f, 0.35f, 2.2f), (3.01f, 0.45f, 2.4f), (4.17f, 0.30f, 3.6f), (5.43f, 0.18f, 5.5f), (6.8f, 0.10f, 8f) })
            for (var i = 0; i < sound.Length; i++)
            {
                var t = (double)i / Rate;
                sound[i] += part * (float)(Math.Exp(-t * fade) * Math.Sin(Math.Tau * 196 * tone * t));
            }
        for (var i = 0; i < sound.Length; i++) sound[i] *= MathF.Min(1, i / (Rate * 0.004f)) * MathF.Min(1, (sound.Length - i) / (Rate * 1.5f));
        var most = sound.Max(MathF.Abs);
        for (var i = 0; i < sound.Length; i++) sound[i] *= Peak / most;
        return sound;
    }

    /// <summary>The samples from number at on, left and right in turn, of a bell at this place.</summary>
    public static void Fill(long at, Span<short> into, Vector3 place, Ear from, Ear to, int strokes = 12)
    {
        var (one, many, (left, right), (left2, right2)) = (One.Value, into.Length / 2, from.Hears(place), to.Hears(place));
        for (var i = 0; i < many; i++)
        {
            var sum = 0f;
            for (var s = 0; s < strokes; s++)
            {
                var k = at + i - (long)(s * Apart * Rate);
                if (k < 0) break;
                if (k < one.Length) sum += one[k];
            }
            var part = (float)i / many;
            var (l, r) = (left + (left2 - left) * part, right + (right2 - right) * part);
            var top = MathF.Max(l, r);
            if (top > 0) sum = Soft(sum * top) / top;               // rounded off by the louder side, so the other keeps its share and the bell its place
            into[2 * i] = (short)(sum * l * 32767);
            into[2 * i + 1] = (short)(sum * r * 32767);
        }
    }
}
