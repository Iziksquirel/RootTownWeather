using ChaosGate;

namespace RootTownWeather;

/// <summary>Things in the root towns that move by themselves, like Mac Anu's banners, are only drawn up to a distance that is written down for each (about 3,000 for a banner), whatever
/// the game's settings for distance say. So a banner in full view was gone after a small step back. With this they are drawn from everywhere in the town.</summary>
public sealed class Far : IDisposable
{
    /// <summary>Reached when something is too far away: the game looks here whether it has a limit at all (0 = none), and goes on 34 bytes later if not.</summary>
    public const long Site = 0x14106EA20;
    private const string Signature = "F7 C1 00 00 80 7F 0F 95 C0 85 C9 0F 98 C2 F7 C1 FF FF FF 7F 0F 85 75 FD FF FF 20 C2 0F 85 6D FD FF FF 48 8B 4F 08 48 8B 45 D0 48 8B 90 B8 02 00 00 48 39 D1 0F 83 BA 00 00 00 48 8B 90 B0 02 00 00 4C 69 C1 38 01 00 00";
    private CodePatch? _patch;
    private bool _tried;
    private nint _site;

    /// <summary>What went wrong, or null.</summary>
    public string? Wrong { get; private set; }

    /// <summary>Lifts the limits, or gives them back. Call it every frame. Returns what happened when something changed, for the log.</summary>
    public string? Keep(GameMemory mem, bool all)
    {
        if (!mem.Available || all == (_patch != null) || Wrong != null) return null;
        if (!all) { Dispose(); return "as in the game"; }
        if (!_tried)
        {
            _tried = true;
            if ((_site = (nint)mem.Resolve("roottownweather.far", Signature)) == 0) return Wrong = "not found";
        }
        _patch = mem.PatchCode(_site, [0xF7, 0xC1], [0xEB, 0x20]);       // a jump to where things without a limit go on
        return _patch == null ? Wrong = "not changed" : "drawn from everywhere";
    }

    public void Dispose()
    {
        _patch?.Dispose();
        _patch = null;
    }
}
