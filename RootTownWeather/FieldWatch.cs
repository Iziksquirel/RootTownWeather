using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

namespace RootTownWeather;

/// <summary>
/// Notes down where the game keeps the field or dungeon that the player is in, each time it works on it. Nothing in the game is changed by it.
/// The jump lies behind the function's start, as other addons look for that start or watch it.
/// </summary>
internal sealed unsafe class FieldWatch : IDisposable
{
    public const string Signature = "55 41 57 41 56 56 57 53 48 81 EC E8 00 00 00 48 8D AC 24 80 00 00 00 48 C7 45 60 FE FF FF FF 48 89 D7 48 FF 82 50 B5 00 00";
    public const int Site = 0x29;
    private static readonly byte[] Old = [0x4C, 0x89, 0xC3, 0x48, 0x89, 0xCE];        // mov rbx, r8; mov rsi, rcx
    private const string NotesKey = "ChaosGate.RootTownWeather.Field1";
    private const int Scene = 0, Seen = 8;

    private CodePatch? _patch;
    private byte* _notes;
    private bool _tried;
    private uint _seen;
    private double _seenAt = double.NegativeInfinity;

    /// <summary>Puts it in once the game's memory can be read. Returns what happened, once, for the log.</summary>
    public string? Install(GameMemory mem)
    {
        if (_tried || !mem.Available) return null;
        _tried = true;
        var found = mem.Resolve("roottownweather.field", Signature);
        if (found == 0) return "not found";
        var (from, now) = (found + Site, new byte[Old.Length]);
        if (mem.ReadBytes(from, now) != now.Length || !now.AsSpan().SequenceEqual(Old)) return "different";
        // The notes outlive the plugin, as the code does
        if (!nint.TryParse(Environment.GetEnvironmentVariable(NotesKey), out var kept) || kept == 0)
        {
            kept = (nint)NativeMemory.AllocZeroed(16);
            Environment.SetEnvironmentVariable(NotesKey, kept.ToString());
        }
        _notes = (byte*)kept;
        _seen = Volatile.Read(ref *(uint*)(_notes + Seen));
        // push rax; mov rax, notes; mov [rax], rdi; inc dword [rax+8]; pop rax; the two that the jump took; jmp back
        byte[] code = [0x50, 0x48, 0xB8, 0, 0, 0, 0, 0, 0, 0, 0, 0x48, 0x89, 0x38, 0xFF, 0x40, Seen, 0x58, .. Old, 0xE9, 0, 0, 0, 0];
        BinaryPrimitives.WriteInt64LittleEndian(code.AsSpan(3), kept);
        var cave = mem.WriteCodeCave("roottownweather.field", code.Length, at =>
        {
            BinaryPrimitives.WriteInt32LittleEndian(code.AsSpan(code.Length - 4), checked((int)(from + Old.Length - (at + code.Length))));
            return code;
        });
        if (cave == 0) return "no room for the code";
        byte[] jump = [0xE9, 0, 0, 0, 0, 0x90];
        BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(1), checked((int)(cave - (from + 5))));
        _patch = mem.PatchCode(from, Old, jump);
        return _patch == null ? "not changed" : "added";
    }

    /// <summary>The field or dungeon, or 0. Only right after the game used it, as it lets go of it on leaving. Call it every frame.</summary>
    public nint Now(double now)
    {
        if (_patch == null) return 0;
        var seen = Volatile.Read(ref *(uint*)(_notes + Seen));
        if (seen != _seen) (_seen, _seenAt) = (seen, now);
        return now - _seenAt > 0.15 ? 0 : Volatile.Read(ref *(nint*)(_notes + Scene));
    }

    public void Dispose()
    {
        _patch?.Dispose();
        _patch = null;
    }
}
