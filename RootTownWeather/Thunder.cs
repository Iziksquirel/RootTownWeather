using ChaosGate;

namespace RootTownWeather;

/// <summary>In an area with thunder weather, the game lays a half white picture over the whole screen at every close thunderclap and lets it fade over 10 steps. This leaves that
/// picture out, for players who are sensitive to flashing or just don't like it. The thunder and the bolts in the sky stay as they are.</summary>
public sealed class Thunder : IDisposable
{
    /// <summary>Where the game looks at whether lightning struck: test al, 1; je past the white picture.</summary>
    public const long Site = 0x1402713BA;
    // From two bytes before it up to the test for the sound of thunder: a free place for the picture is looked for, and its colours are written
    private const string Signature = "A8 01 74 34 48 8B 85 58 19 00 00 66 83 B8 98 A8 00 00 00 74 2D 66 83 B8 BC A8 00 00 00 74 27 66 83 B8 E0 A8 00 00 00 74 24 66 83 B8 04 A9 00 00 00 74 21 0F 1F 44 00 00 F6 C2 01 75 4F E9 A6 00 00 00 31 C0 EB 13 B8 01 00 00 00 EB 0C B8 02 00 00 00 EB 05 B8 03 00 00 00 48 8D 04 C0 48 8B 8D 10 17 00 00 C7 44 81 18 03 00 00 00 66 C7 44 81 1C 0A 00 F3 0F 7F 34 81 49 B8 FF FF FF 80 FF FF FF 00 4C 89 44 81 10";
    private CodePatch? _patch;
    private bool _tried;
    private nint _site;

    /// <summary>What went wrong, or null.</summary>
    public string? Wrong { get; private set; }

    /// <summary>Leaves the flash out, or gives it back. Call it every frame. Returns what happened when something changed, for the log.</summary>
    public string? Keep(GameMemory mem, bool calm)
    {
        if (!mem.Available || calm == (_patch != null) || Wrong != null) return null;
        if (!calm) { Dispose(); return "as in the game"; }
        if (!_tried)
        {
            _tried = true;
            var found = mem.Resolve("roottownweather.thunder", Signature);
            if (found == 0) return Wrong = "not found";
            _site = (nint)(found + 2);
        }
        _patch = mem.PatchCode(_site, [0x74, 0x34], [0xEB, 0x34]);       // je becomes jmp
        return _patch == null ? Wrong = "not changed" : "left out";
    }

    public void Dispose()
    {
        _patch?.Dispose();
        _patch = null;
    }
}
