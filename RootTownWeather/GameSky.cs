using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using ChaosGate;

namespace RootTownWeather;

/// <summary>A corner of a triangle in the town's world. An alpha of 80h covers what is behind it. DX, DY and DZ are how far it has moved since the game's step before.</summary>
public readonly record struct Corner(float X, float Y, float Z, uint Colour, float DX = 0, float DY = 0, float DZ = 0, float None = 0);

/// <summary>Where the player looks from: the eye, the directions of the picture, and how wide it is.</summary>
public sealed record Camera
{
    public Vector3 Eye, Right, Up, Ahead;
    /// <summary>How far to the side something at distance 1 is at the picture's edge.</summary>
    public float Wide, High;

    /// <summary>Reads the game's two matrices: the view, then view x projection. The picture is centred on 2048 and is 512 x 448. Null when they make no sense.</summary>
    public static Camera? Of(ReadOnlySpan<float> m)
    {
        foreach (var x in m) if (!float.IsFinite(x)) return null;
        var clip = m[16..];
        for (var r = 0; r < 4; r++)                                     // the view's depth is the other's w
            if (MathF.Abs(m[r * 4 + 2] - clip[r * 4 + 3]) > 0.001f * MathF.Max(1, MathF.Abs(m[r * 4 + 2]))) return null;
        for (var r = 0; r < 3; r++)
            if (new Vector3(m[r * 4], m[r * 4 + 1], m[r * 4 + 2]).LengthSquared() is < 0.95f or > 1.05f) return null;
        if (!Matrix4x4.Invert(new(m[0], m[1], m[2], 0, m[4], m[5], m[6], 0, m[8], m[9], m[10], 0, m[12], m[13], m[14], 1), out var back)) return null;
        var ahead = new Vector3(m[2], m[6], m[10]);
        // what moves the picture to the right and up, taken from the projection itself, so its signs don't matter
        var right = new Vector3(clip[0], clip[4], clip[8]) - 2048 * ahead;
        var down = new Vector3(clip[1], clip[5], clip[9]) - 2048 * ahead;
        var (x1, y1) = (right.Length(), down.Length());
        if (x1 < 50 || y1 < 50) return null;
        return new() { Eye = back.Translation, Ahead = ahead, Right = right / x1, Up = -down / y1, Wide = 256 / x1, High = 224 / y1 };
    }

    /// <summary>Whether something far away in this direction is in the picture, or near enough to come in with the next turn of the camera.</summary>
    public bool Facing(Vector3 way, float more = 0)
    {
        var w = Vector3.Dot(way, Ahead);
        return w > 0 && MathF.Abs(Vector3.Dot(way, Right)) < (Wide * 1.6f + more) * w + more && MathF.Abs(Vector3.Dot(way, Up)) < (High * 1.25f + more) * w + more;
    }

    /// <summary>Whether any of something this large can be in the picture, or come in with the next turn of the camera. Facing asks only for its middle, so large things that are near would vanish while their edge is still seen.</summary>
    public bool Sees(Vector3 at, float size)
    {
        var way = at - Eye;
        var w = Vector3.Dot(way, Ahead);
        bool In(float off, float wide) => MathF.Abs(off) < MathF.Max(0, w) * wide + size * MathF.Sqrt(1 + wide * wide);
        return w > -size && In(Vector3.Dot(way, Right), Wide * 1.3f) && In(Vector3.Dot(way, Up), High * 1.3f);
    }
}

/// <summary>
/// Lets the game draw see-through triangles in a root town, with its own depth (dev/sky.asm). It is only put in when all the game code that
/// it relies on looks exactly as in client 0.1.825a. The game's own data is not changed, and the drawing ends by itself when the addon stops.
/// </summary>
internal sealed unsafe class GameSky : IDisposable
{
    private const string NotesKey = "ChaosGate.RootTownWeather.4";      // a new number whenever the notes change
    private const int Town = 0, Seen = 4, Object = 8, Bright = 0x10, Live = 0x14, Hung = 0x18, Call = 0x20, Busy = 0x28, NotesSize = 0x40, RoomSize = 0xC0000, Rooms = 8, OwnAddresses = 3;
    private const int TownNumber = 0x7C80, View = 0x7A08;
    // Mac Anu: whether its Christmas version is up; its light bulbs (32 bytes each); the chests around the snowman (0x50 bytes each)
    private const int Winter = 0x7C82, BulbsAt = 0x6EF0, GiftsAt = 0x6E88, Golden = 4;
    /// <summary>The most corners that fit: the game takes 8,190 in one list, and this uses three.</summary>
    public const int List = 8190, Most = 3 * List;
    // The table in dev/sky.asm: 0 = the notes, else a game address
    private static readonly long[] Table = [0, 0x140C0EBC0, 0x141522958, 0x141522960, 0x140602980, SkyCode.Back, 0x140613CF0, SkyCode.ShineBack, 0x14027A0F0];

    private const int Mark = 0x594B53;                                  // MARK in dev/sky.asm

    private CodePatch? _patch, _shine;
    private byte* _notes;
    private int _room;
    private uint _seen;
    private double _seenAt = double.NegativeInfinity;
    private bool _tried;
    private readonly byte[] _matrices = new byte[0x80];

    public bool Works => _patch != null;

    /// <summary>Puts it in once the game's memory can be read. Returns what happened, once, for the log.</summary>
    public string? Install(GameMemory mem)
    {
        if (_tried || !mem.Available) return null;
        _tried = true;
        return Put(mem);
    }

    private string Put(GameMemory mem)
    {
        var found = mem.Resolve("roottownweather.town", SkyCode.Signature);
        if (found == 0) return "not found";
        nint Real(long address) => (nint)(found + (address - SkyCode.Base));
        foreach (var (at, want) in SkyCode.Expected)
        {
            var now = new byte[want.Length];
            if (mem.ReadBytes(Real(at), now) != now.Length || !now.AsSpan().SequenceEqual(want)) return $"different at {at:X}";
        }
        // The notes outlive the plugin, as the code does, since the game may still be in it when the plugin is turned off
        if (!nint.TryParse(Environment.GetEnvironmentVariable(NotesKey), out var kept) || kept == 0)
        {
            kept = (nint)NativeMemory.AllocZeroed(NotesSize + RoomSize * Rooms);
            Environment.SetEnvironmentVariable(NotesKey, kept.ToString());
        }
        _notes = (byte*)kept;
        TakeDown();
        _seen = Volatile.Read(ref *(uint*)(_notes + Seen));
        var code = (byte[])SkyCode.Code.Clone();
        var table = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(4));
        for (var i = 0; i < Table.Length; i++) BinaryPrimitives.WriteInt64LittleEndian(code.AsSpan(table + 8 * i), Table[i] == 0 ? (nint)_notes : Real(Table[i]));
        var cave = mem.WriteCodeCave("roottownweather", code.Length, at =>
        {
            for (var i = code.Length - 8 * OwnAddresses; i < code.Length; i += 8)
                BinaryPrimitives.WriteInt64LittleEndian(code.AsSpan(i), at + BinaryPrimitives.ReadInt64LittleEndian(SkyCode.Code.AsSpan(i)));
            return code;
        });
        if (cave == 0) return "no room for the code";
        var (from, old, jump) = (Real(SkyCode.Site), new byte[5], new byte[5]);
        if (mem.ReadBytes(from, old) != 5) return "not readable";
        jump[0] = 0xE9;
        BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(1), checked((int)(cave + BinaryPrimitives.ReadInt32LittleEndian(code) - (from + 5))));
        _patch = mem.PatchCode(from, old, jump);
        if (_patch == null) return "not changed";
        // Only next to Inkwell does this one make a difference, so the rest works without it
        (from, old) = (Real(SkyCode.Shine), new byte[SkyCode.ShineWas.Length]);
        if (mem.ReadBytes(from, old) != old.Length || !old.AsSpan().SequenceEqual(SkyCode.ShineWas)) return "added, but Inkwell's glow stays on the sky";
        jump = [0xE9, 0, 0, 0, 0];
        BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(1), checked((int)(cave + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(8)) - (from + 5))));
        _shine = mem.PatchCode(from, old[..5], jump);
        return _shine == null ? "added, but Inkwell's glow stays on the sky" : "added";
    }

    /// <summary>The root town that the game is drawing right now (3 = Carmina Gadelica) and its camera, or 0. Call it every frame.</summary>
    public (int Town, Camera? Camera, bool Festive) Look(GameMemory mem, double now)
    {
        if (!Works) return (0, null, false);
        var seen = Volatile.Read(ref *(uint*)(_notes + Seen));
        if (seen != _seen) (_seen, _seenAt) = (seen, now);
        if (now - _seenAt > 0.15) return (0, null, false);               // the object is only safe to read right after the game used it
        return Read(mem);
    }

    /// <summary>The object of the root town that the game is drawing right now, or 0. Right after Look.</summary>
    public nint Here(double now) => Works && now - _seenAt <= 0.15 ? Volatile.Read(ref *(nint*)(_notes + Object)) : 0;

    /// <summary>The same while the game is drawing a town, from what Await calls.</summary>
    public (int Town, Camera? Camera, bool Festive) Read(GameMemory mem)
    {
        var town = Volatile.Read(ref *(nint*)(_notes + Object));
        Span<byte> two = stackalloc byte[3];
        if (town == 0 || mem.ReadBytes(town + TownNumber, two) != 3 || mem.ReadBytes(town + View, _matrices) != _matrices.Length) return (0, null, false);
        return (BitConverter.ToUInt16(two), Camera.Of(MemoryMarshal.Cast<byte, float>(_matrices)), two[Winter - TownNumber] == 1);
    }

    /// <summary>
    /// Calls this once, from the middle of the first picture that the game draws of a root town, so that what is hung then is already in that picture.
    /// Null = no longer; it is not running any more when this returns. It must not throw.
    /// </summary>
    public void Await(Action? first)
    {
        if (_notes == null || first != null && !Works) return;
        if (first == null)
        {
            Interlocked.Exchange(ref *(long*)(_notes + Call), 0);
            var wait = new SpinWait();
            // Not for ever, should the two wait for each other; .NET keeps the code of a plugin that is still running
            for (var from = Environment.TickCount64; Volatile.Read(ref *(int*)(_notes + Busy)) != 0 && Environment.TickCount64 - from < 1000;) wait.SpinOnce();
            return;
        }
        if (Volatile.Read(ref *(long*)(_notes + Call)) != 0) return;
        if (_first != first) (_first, _called) = (first, new(() => _first!()));
        Volatile.Write(ref *(long*)(_notes + Call), Marshal.GetFunctionPointerForDelegate(_called!));
    }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void Called();
    private Action? _first;
    private Called? _called;                                              // kept here, as the game only has its address

    /// <summary>The Christmas town's light bulbs, how many chests are around the snowman, and the golden one among them, as the game has put them up. Only right after Look; what makes no sense is left out.</summary>
    public (List<Bulb> Bulbs, int Chests, Chest? Gold) Decorations(GameMemory mem)
    {
        var (bulbs, chests, gold) = (new List<Bulb>(), 0, (Chest?)null);
        var town = Volatile.Read(ref *(nint*)(_notes + Object));
        byte[]? All(int at, int size, int most)
        {
            Span<byte> head = stackalloc byte[16];
            if (town == 0 || mem.ReadBytes(town + at, head) != 16) return null;
            var (from, many) = (BitConverter.ToInt64(head), BitConverter.ToInt64(head[8..]));
            if (from < 0x10000 || from % 4 != 0 || many <= 0 || many > most) return null;
            var all = new byte[many * size];
            return mem.ReadBytes((nint)from, all) == all.Length ? all : null;
        }
        static Vector3 Row(Vector4 v) => new(v.X, v.Y, v.Z);
        static Vector3? Place(ReadOnlySpan<byte> b)
        {
            var v = MemoryMarshal.Read<Vector3>(b);
            return float.IsFinite(v.LengthSquared()) && v.Length() is > 1 and < 20000 ? v : null;
        }
        if (All(BulbsAt, 32, 2000) is { } b)
            for (var i = 0; i < b.Length; i += 32)
                if (Place(b.AsSpan(i)) is { } at && b[i + 12] <= 1) bulbs.Add(new(at, b[i + 12] == 1, BitConverter.ToInt32(b, i + 16) == 0));
        if (All(GiftsAt, 0x50, 64) is { } g)
            for (var i = 0; i < g.Length; i += 0x50)
                if (Place(g.AsSpan(i + 0x40)) is { } at && Vector2.Distance(new(at.X, at.Y), new(-1, -5201)) < 1500)
                {
                    chests++;
                    var turn = MemoryMarshal.Cast<byte, Vector4>(g.AsSpan(i + 0x10, 0x30));
                    var (x, y, z) = (Row(turn[0]), Row(turn[1]), Row(turn[2]));
                    if (BitConverter.ToInt64(g, i) == Golden && x.Length() is > 0.3f and < 6 && y.Length() is > 0.3f and < 6 && z.Length() is > 0.3f and < 6) gold = new(at, x, y, z);
                }
        return (bulbs, chests, gold);
    }

    /// <summary>Hangs triangles in that town, the first ones behind. Bright: the sky is, so with Inkwell on none of them is to be a source of glow. Call it every frame; step: the one they are made for (Step now, or the next). It ends by itself ten of the game's pictures after the last call.</summary>
    public void Hang(int town, ReadOnlySpan<Corner> corners, uint step, bool bright)
    {
        if (!Works) return;
        Volatile.Write(ref *(int*)(_notes + Bright), bright ? Mark : 0);
        _hungFor = step;                                                 // the step they were made for, even if the game went on meanwhile
        if (corners.Length == 0 || corners.Length > Most || corners.Length % 3 != 0) { TakeDown(); return; }
        var start = _notes + NotesSize + _room * RoomSize;               // the game may still be drawing the ones before
        _room = (_room + 1) % Rooms;
        corners.CopyTo(new(start + 0x20, corners.Length));
        *(uint*)(start + 0x10) = _hungFor;
        for (var i = 0; i < 4; i++) *(int*)(start + 4 * i) = Math.Clamp(corners.Length - i * List, 0, List) / 3;
        Volatile.Write(ref *(nint*)(_notes + Hung), (nint)start);
        Volatile.Write(ref *(int*)(_notes + Town), town);
        Volatile.Write(ref *(int*)(_notes + Live), 10);
    }

    /// <summary>Whether the game's next picture already has its triangles. On a fast screen the plugin is asked several times for each of the game's pictures; hanging new ones
    /// each time would soon write over those that the game still moves between two of its steps.</summary>
    public bool Ready => Works && _hungFor == Volatile.Read(ref *(uint*)(_notes + Seen)) + 1 && Volatile.Read(ref *(int*)(_notes + Live)) > 0;
    private uint _hungFor;

    /// <summary>The game's step that it draws now. It goes up by one with each.</summary>
    public uint Step => Works ? Volatile.Read(ref *(uint*)(_notes + Seen)) : 0;

    public void TakeDown()
    {
        if (_notes != null) Volatile.Write(ref *(int*)(_notes + Live), 0);
    }

    public void Dispose()
    {
        Await(null);
        TakeDown();
        _shine?.Dispose();
        _patch?.Dispose();
        _shine = _patch = null;
    }
}
