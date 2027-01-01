using System.Buffers.Binary;
using ChaosGate;

namespace RootTownWeather;

/// <summary>The game draws a picture in layers, one after the other. Dun Loireag's own sea of clouds is in layer 14h, but the see-through runes around the Chaos Gate are in 0Ah, before it: wherever
/// the clouds are behind the runes in the picture, they were painted over them, and the rings broke off in the middle of the air. The same went for this addon's rain and snow (0Ch), and for the rings
/// of players who log in or out (14h too). With this the clouds come right before the runes, and still after the town itself, which stands in them. Fort Ouph has its clouds in front of everything anyway.
/// While the gate is in use it has a second set of rings, which the game draws in layer 0, with the town: before the clouds wherever those are. It goes into 0Ah, to the runes.</summary>
public sealed class Clouds : IDisposable
{
    /// <summary>The layer in "mov dx, 14h", where the game hands on the clouds.</summary>
    public const long Site = 0x1410770EC;
    // From the last of the values before it up to the call
    private const string Signature = "C6 44 24 58 01 C7 44 24 50 00 00 7A 44 C6 44 24 40 00 48 C7 44 24 38 00 00 00 00 48 C7 44 24 30 04 00 00 00 48 C7 44 24 20 00 00 00 00 48 89 F9 66 BA 14 00 4C 8D 85 70 02 00 00 49 89 F1 E8 A3 F7 FC FF";
    private const int In = 50;
    /// <summary>Where the second set of rings is handed on: "mov [rsp+20h], r15", and after it rcx, rdx and the layer, 0.</summary>
    public const long RingsSite = 0x141077238;
    private const string RingsSignature = "8B 85 C0 02 00 00 83 B8 88 02 00 00 00 74 22 48 05 70 02 00 00 48 89 44 24 28 4C 89 7C 24 20 48 89 F1 48 89 FA 45 31 C0 4D 89 E9";
    private const int RingsIn = 26, RingsPast = 14;
    // The same four, but 0Ah for the layer, and back to after them
    private static readonly byte[] RingsCode = [0x4C, 0x89, 0x7C, 0x24, 0x20, 0x48, 0x89, 0xF1, 0x48, 0x89, 0xFA, 0x41, 0xB8, 0x0A, 0, 0, 0, 0xE9, 0, 0, 0, 0];
    private CodePatch? _patch, _rings;
    private nint _ringsSite, _ringsCave;
    private bool _tried;
    private nint _site;

    /// <summary>What went wrong, or null.</summary>
    public string? Wrong { get; private set; }

    /// <summary>Puts the clouds behind, or back to where the game has them. Call it every frame. Returns what happened when something changed, for the log.</summary>
    public string? Keep(GameMemory mem, bool behind)
    {
        if (!mem.Available || behind == (_patch != null) || Wrong != null) return null;
        if (!behind) { Dispose(); return "as in the game"; }
        if (!_tried)
        {
            _tried = true;
            var found = mem.Resolve("roottownweather.clouds", Signature);
            if (found == 0) return Wrong = "not found";
            _site = (nint)(found + In);
            if (mem.Resolve("roottownweather.gaterings", RingsSignature) is not 0 and var rings)
            {
                _ringsSite = (nint)(rings + RingsIn);
                _ringsCave = mem.WriteCodeCave("roottownweather.gaterings", RingsCode.Length, at =>
                {
                    var code = (byte[])RingsCode.Clone();
                    BinaryPrimitives.WriteInt32LittleEndian(code.AsSpan(code.Length - 4), checked((int)(_ringsSite + RingsPast - (at + code.Length))));
                    return code;
                });
            }
        }
        _patch = mem.PatchCode(_site, [0x14, 0x00], [0x09, 0x00]);
        if (_patch == null) return Wrong = "not changed";
        if (_ringsCave != 0)
        {
            var jump = new byte[] { 0xE9, 0, 0, 0, 0 };
            BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(1), checked((int)(_ringsCave - (_ringsSite + 5))));
            _rings = mem.PatchCode(_ringsSite, RingsCode[..5], jump);
        }
        return "behind the gate's runes" + (_rings != null ? " and the rings of a gate in use" : ", but not behind the rings of a gate in use");
    }

    public void Dispose()
    {
        _rings?.Dispose();
        _patch?.Dispose();
        (_patch, _rings) = (null, null);
    }
}
