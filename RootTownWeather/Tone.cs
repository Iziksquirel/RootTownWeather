using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using ChaosGate;

namespace RootTownWeather;

/// <summary>A lamp that shines on a part of the town by night: where in the town (or in the shop's own model), how far it shines, its light.</summary>
/// <param name="Box">Not 0: it only shines this far to each side, on what is inside the shop.</param>
public readonly record struct Lamp(Vector3 At, float Radius, Vector3 Colour, float Box = 0);

/// <summary>What is left of the day's colours at night. Sky: by height in the sky's own numbers (X), its red, green and blue.</summary>
public sealed record NightLook(Vector4[] Sky, Vector3 Cloud, Vector3 Ground, Vector3 Extra, Vector3 Water, Vector3 OnPeople, Vector3 SunOnPeople)
{
    /// <summary>Mac Anu at Christmas: the chests around the snowman, and the snowman.</summary>
    public Vector3 Gift = Vector3.One, Snowman = Vector3.One;
}

/// <summary>What a town's colours are multiplied with right now.</summary>
public struct Shade
{
    public Vector4[] Sky;
    public Vector3 Cloud, Ground, Extra, Water, Gift, Snowman, OnPeople, SunOnPeople;
    /// <summary>How much of the sun is seen, and how bright the lamps are: 0 to 1.</summary>
    public float Sun, Lamps;
    /// <summary>How far the evening sun and its shadows, which are painted into Mac Anu's ground, are evened out: 0 to 1.</summary>
    public float Even;
}

/// <summary>
/// The time of day in a root town (dev/tone.c). The game works out the colour of every corner anew for each picture, and gets other ones for the town's
/// own parts and a dimmer light for people. No file and nothing in the game's memory of the town changes. Only put in when the game's code is the known one.
/// </summary>
internal sealed unsafe class Tone : IDisposable
{
    private const string NotesKey = "ChaosGate.RootTownWeather.Tone5";  // a new number whenever Notes in dev/tone.c changes
    /// <summary>Another addon can let night fall around one spot. Its notes start with how dark it is there, and their address stands under a key that ends like this.</summary>
    private const string SpotKey = ".Night1";
    private static string? _spot;
    private static long _spotAt = long.MinValue / 2;
    private const int On = 0, Version = 8, SeenAt = 12, Room = 0x10, Mixed = 0x18, Many = 0x20, Glare = 0x24, All = 0x28, SunLight = 0x38, SunIs = 0x48, Tint = 0x58, Sky = Tint + 256, Glow = Sky + 128, Made = Glow + 48 * 32, Known = Made + 4 * Entries;
    private const int Entries = 640, Follow = Known + 40 * Entries + 96 * 1024, Armed = Follow + 400, Few = Armed + 8, Ready = Few + 1024, ReadySize = 8 + Made - All, NotesSize = Ready + 4 * ReadySize + 64;

    private readonly CodePatch?[] _patches = new CodePatch?[ToneCode.Sites.Length];
    private byte* _notes;
    private bool _tried;
    private readonly float[] _last = new float[(Made - All) / 4], _next = new float[(Made - All) / 4];

    public bool Works => _patches[^1] != null;
    /// <summary>Goes up while the game draws parts of the town that is on.</summary>
    public uint Seen => _notes == null ? 0 : Volatile.Read(ref *(uint*)(_notes + SeenAt));

    /// <summary>How dark it is around another addon's spot of night right now, 0 to 1.</summary>
    public static float Candle => nint.TryParse(Spot(), out var at) && at != 0 ? Math.Clamp(Volatile.Read(ref *(float*)at), 0, 1) : 0;
    private static string? Spot()
    {
        if (_spot == null && Environment.TickCount64 - _spotAt > 2000)       // it may be turned on later
        {
            _spotAt = Environment.TickCount64;
            foreach (var key in Environment.GetEnvironmentVariables().Keys) if (key is string k && k.StartsWith("ChaosGate.", StringComparison.Ordinal) && k.EndsWith(SpotKey, StringComparison.Ordinal)) _spot = k;
        }
        return _spot == null ? null : Environment.GetEnvironmentVariable(_spot);
    }

    public string? Install(GameMemory mem)
    {
        if (_tried || !mem.Available) return null;
        _tried = true;
        var said = Put(mem);
        if (!Works) Dispose();                                          // all of it or nothing
        return said;
    }

    private string Put(GameMemory mem)
    {
        var found = mem.Resolve("roottownweather.tone", ToneCode.Signature);
        if (found == 0) return "not found";
        nint Real(long address) => (nint)(found + (address - ToneCode.Base));
        foreach (var (at, want) in ToneCode.Expected)
        {
            var now = new byte[want.Length];
            if (mem.ReadBytes(Real(at), now) != now.Length || !now.AsSpan().SequenceEqual(want)) return $"different at {at:X}";
        }
        if (!nint.TryParse(Environment.GetEnvironmentVariable(NotesKey), out var kept) || kept == 0)       // they outlive the plugin, as the code does
        {
            kept = (nint)NativeMemory.AlignedAlloc(NotesSize, 64);
            NativeMemory.Clear((void*)kept, NotesSize);
            *(nint*)(kept + Room) = (nint)NativeMemory.AllocZeroed(ToneCode.RoomSize);
            *(nint*)(kept + Mixed) = (nint)NativeMemory.AllocZeroed(ToneCode.RoomSize);
            Environment.SetEnvironmentVariable(NotesKey, kept.ToString());
        }
        _notes = (byte*)kept;
        Off();
        for (var i = 0; i < ToneCode.Parts.Length; i++)
        {
            var (count, room, sum, town, kind, lamp, lamps, x, y, z, unit) = ToneCode.Parts[i];
            var to = _notes + Known + 40 * i;
            (*(int*)to, *(int*)(to + 4), *(ulong*)(to + 8), *(ushort*)(to + 16), *(ushort*)(to + 18), *(ushort*)(to + 20), *(ushort*)(to + 22)) = (count, room, sum, (ushort)town, (ushort)kind, (ushort)lamp, (ushort)lamps);
            (*(float*)(to + 24), *(float*)(to + 28), *(float*)(to + 32), *(float*)(to + 36)) = (x, y, z, unit);
        }
        foreach (var part in ToneCode.Parts) _notes[Few + (part.Count >> 3 & 1023)] |= (byte)(1 << (part.Count & 7));
        Volatile.Write(ref *(int*)(_notes + Many), ToneCode.Parts.Length);
        var block = (byte[])ToneCode.Code.Clone();
        var table = BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(8));
        BinaryPrimitives.WriteInt64LittleEndian(block.AsSpan(table), (nint)_notes);
        for (var i = 0; i < ToneCode.Sites.Length; i++) BinaryPrimitives.WriteInt64LittleEndian(block.AsSpan(table + 8 + 8 * i), Real(ToneCode.Sites[i].Back));
        var cave = mem.WriteCodeCave("roottownweather-tone", block.Length, _ => block);
        if (cave == 0) return "no room for the code";
        for (var i = 0; i < ToneCode.Sites.Length; i++)
        {
            var (from, old, jump) = (Real(ToneCode.Sites[i].At), new byte[5], new byte[5]);
            if (mem.ReadBytes(from, old) != 5) return "not readable";
            jump[0] = 0xE9;
            BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(1), checked((int)(cave + BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(4 * i)) - (from + 5))));
            if ((_patches[i] = mem.PatchCode(from, old, jump)) == null) return "not changed";
        }
        return "added";
    }

    /// <summary>Gives the town these colours from its next picture on.</summary>
    public void Set(Town town, in Shade s)
    {
        if (!Works) return;
        Volatile.Write(ref *(int*)(_notes + Armed), 0);
        var f = _next.AsSpan();
        Fill(f, town, s);
        // the colours of a whole town are only made anew when the change could be seen
        var far = false;
        for (var i = 0; i < f.Length && !far; i++) far = MathF.Abs(f[i] - _last[i]) > 0.003f;
        if (far || *(int*)(_notes + On) != town.Number)
        {
            f.CopyTo(_last);
            f.CopyTo(new(_notes + All, f.Length));
            var version = Volatile.Read(ref *(uint*)(_notes + Version)) + 1;
            Volatile.Write(ref *(uint*)(_notes + Version), version == 0 ? 1 : version);
        }
        Volatile.Write(ref *(int*)(_notes + Glare), s.Sun < 0.6f ? 1 : 0);
        Volatile.Write(ref *(int*)(_notes + On), town.Number);
    }

    /// <summary>In no root town: the colours that each of them gets as soon as the game begins to draw it, so that already its first picture is right.</summary>
    public void Expect(double time, Func<IEnumerable<(Town Town, Shade Shade)>> towns)
    {
        if (!Works) return;
        if (*(int*)(_notes + On) != 0)                                  // just left one, or the game has just begun one: that shows within a moment
        {
            if (Seen != _live) (_live, _liveAt) = (Seen, time);
            if (time - _liveAt is >= 0 and < 0.25) return;
            Off();
        }
        if (Volatile.Read(ref *(int*)(_notes + Armed)) == 1 && time - _readyAt is >= 0 and < 1) return;
        _readyAt = time;
        Volatile.Write(ref *(int*)(_notes + Armed), 0);
        for (var i = 0; i < 4; i++) *(int*)(_notes + Ready + i * ReadySize) = 0;
        var k = 0;
        foreach (var (town, shade) in towns())
        {
            if (k == 4) break;
            var to = _notes + Ready + k++ * ReadySize;
            Fill(new((float*)(to + 8), _next.Length), town, shade);
            (*(int*)to, *(int*)(to + 4)) = (town.Number, shade.Sun < 0.6f ? 1 : 0);
        }
        _last.AsSpan().Fill(float.MaxValue);                            // what is in the notes may change without Set
        Volatile.Write(ref *(int*)(_notes + Armed), 1);
    }
    private uint _live;
    private double _liveAt = double.NegativeInfinity, _readyAt = double.NegativeInfinity;

    private static void Fill(Span<float> f, Town town, in Shade s)
    {
        f.Clear();
        static void Three(Span<float> f, int at, Vector3 v, float w = 0) { var k = (at - All) / 4; (f[k], f[k + 1], f[k + 2], f[k + 3]) = (v.X, v.Y, v.Z, w); }
        // At another addon's spot of night people are dimmed as well; the darker of the two counts
        var candle = Candle;
        Vector3 Rest(Vector3 own, Vector3 theirs) { var w = Vector3.One + (theirs - Vector3.One) * candle; return Vector3.Min(Vector3.One, own / w) * (candle > 0 ? 1 : 0) + own * (candle > 0 ? 0 : 1); }
        Three(f, All, Rest(s.OnPeople, new(0.567f, 0.603f, 0.875f)));
        Three(f, SunLight, Rest(s.SunOnPeople, new(0.378f, 0.489f, 0.767f)));
        Three(f, SunIs, new(town.SunColour, 0));
        Three(f, Tint + 16, s.Cloud, 1); Three(f, Tint + 32, s.Ground, 1); Three(f, Tint + 48, s.Extra, 1); Three(f, Tint + 64, s.Water, 1); Three(f, Tint + 80, Vector3.One, s.Sun); Three(f, Tint + 96, s.Gift, 1); Three(f, Tint + 112, s.Snowman, 1);
        for (var i = 0; i < 8; i++) { var v = s.Sky[Math.Min(i, s.Sky.Length - 1)]; Three(f, Sky + 16 * i, new(v.X + (i >= s.Sky.Length ? i : 0), v.Y, v.Z), v.W); }
        f[(Glow + 12 - All) / 4] = s.Even;
        for (var i = 0; i < town.Lamps.Length; i++)
        {
            var lamp = town.Lamps[i];
            var on = s.Lamps;
            Three(f, Glow + 32 * (i + 1), lamp.At, lamp.Box);
            var k = (Glow + 32 * (i + 1) + 16 - All) / 4;
            (f[k], f[k + 1], f[k + 2], f[k + 3]) = (lamp.Radius, lamp.Colour.X * on, lamp.Colour.Y * on, lamp.Colour.Z * on);
        }
    }

    private uint _still, _moved;
    private int _fresh;
    private double _stillAt = double.NegativeInfinity, _movedAt = double.NegativeInfinity;

    /// <summary>Carmina: colours stay as they are, but the game's code notes down where it draws the airship.</summary>
    public void Watch(Town town)
    {
        if (!Works || *(int*)(_notes + On) == town.Number) return;
        Off();
        new Span<float>(_notes + All, 4).Fill(1);
        new Span<float>(_notes + SunLight, 4).Fill(1);
        Volatile.Write(ref *(int*)(_notes + On), town.Number);
    }

    /// <summary>Where a spot on the airship, or on each gondola, is in the town, while the game draws them. Both matrices carry the view of the same picture, so it drops out.</summary>
    public void Moving(Vector3 spot, double time, List<Vector3> to)
    {
        if (!Works) return;
        var (still, moved) = (Volatile.Read(ref *(uint*)(_notes + Follow)), Volatile.Read(ref *(uint*)(_notes + Follow + 4)));
        if (still != _still) (_still, _stillAt) = (still, time);
        if (moved != _moved) (_fresh, _moved, _movedAt) = ((int)Math.Min(4, unchecked(moved - _moved)), moved, time);
        if (!(time - _stillAt < 0.2 && time - _movedAt < 0.2)) return;
        for (var i = 1; i <= _fresh; i++)                               // the last first; two pictures in between would show the same thing twice
            if (Spot(new((float*)(_notes + Follow + 16), 16), new((float*)(_notes + Follow + 80 + 80 * ((_moved - i) & 3) + 16), 16), spot) is { } at && !to.Exists(o => Vector3.Distance(o, at) < 200)) to.Add(at);
    }

    // still * where = ship * spot, for where; each matrix is four columns
    internal static Vector3? Spot(ReadOnlySpan<float> still, ReadOnlySpan<float> ship, Vector3 spot)
    {
        var m = new double[4, 5];
        for (var r = 0; r < 4; r++)
        {
            for (var c = 0; c < 4; c++) m[r, c] = still[4 * c + r];
            m[r, 4] = (double)ship[r] * spot.X + (double)ship[4 + r] * spot.Y + (double)ship[8 + r] * spot.Z + ship[12 + r];
        }
        for (var c = 0; c < 4; c++)
        {
            var best = c;
            for (var r = c + 1; r < 4; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[best, c])) best = r;
            if (!(Math.Abs(m[best, c]) > 1e-9)) return null;
            for (var k = 0; k < 5; k++) (m[c, k], m[best, k]) = (m[best, k], m[c, k]);
            for (var r = 0; r < 4; r++)
            {
                if (r == c) continue;
                var f = m[r, c] / m[c, c];
                for (var k = c; k < 5; k++) m[r, k] -= f * m[c, k];
            }
        }
        var w = m[3, 4] / m[3, 3];
        var at = new Vector3((float)(m[0, 4] / m[0, 0] / w), (float)(m[1, 4] / m[1, 1] / w), (float)(m[2, 4] / m[2, 2] / w));
        return float.IsFinite(at.LengthSquared()) && at.Length() < 60000 ? at : null;
    }

    public void Off()
    {
        if (_notes == null) return;
        Volatile.Write(ref *(int*)(_notes + Armed), 0);
        Volatile.Write(ref *(int*)(_notes + On), 0);
        Volatile.Write(ref *(int*)(_notes + Glare), 0);
    }

    public void Dispose()
    {
        Off();
        for (var i = 0; i < _patches.Length; i++) { _patches[i]?.Dispose(); _patches[i] = null; }
    }
}
