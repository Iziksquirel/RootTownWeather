using ChaosGate;

namespace RootTownWeather;

/// <summary>The game draws a picture in layers, one after the other. Dun Loireag's own sea of clouds is in layer 14h, but the see-through runes around the Chaos Gate are in 0Ah, before it: wherever
/// the clouds are behind the runes in the picture, they were painted over them, and the rings broke off in the middle of the air. The same went for this addon's rain and snow (0Ch), and for the rings
/// of players who log in or out (14h too). With this the clouds come right before the runes, and still after the town itself, which stands in them. Fort Ouph has its clouds in front of everything anyway.</summary>
public sealed class Clouds : IDisposable
{
    /// <summary>The layer in "mov dx, 14h", where the game hands on the clouds.</summary>
    public const long Site = 0x141033B9C;
    // From the last of the values before it up to the call
    private const string Signature = "C6 44 24 58 01 C7 44 24 50 00 00 7A 44 C6 44 24 40 00 48 C7 44 24 38 00 00 00 00 48 C7 44 24 30 04 00 00 00 48 C7 44 24 20 00 00 00 00 48 89 F9 66 BA 14 00 4C 8D 85 70 02 00 00 49 89 F1 E8 53 F8 00 00";
    private const int In = 50;
    private CodePatch? _patch;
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
        }
        _patch = mem.PatchCode(_site, [0x14, 0x00], [0x09, 0x00]);
        return _patch == null ? Wrong = "not changed" : "behind the gate's runes";
    }

    public void Dispose()
    {
        _patch?.Dispose();
        _patch = null;
    }
}
