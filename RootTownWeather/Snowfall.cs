using ChaosGate;

namespace RootTownWeather;

/// <summary>The game lets snow of its own fall in the Christmas Mac Anu, all the time. While it has its fireworks there, this leaves that snow out: the one function that draws it returns at once. The flakes go on falling unseen, so they are simply there again afterwards.</summary>
public sealed class Snowfall : IDisposable
{
    /// <summary>The function that draws the snow; nothing else uses it.</summary>
    public const long Site = 0x1405137C0;
    // In the town's picture, from the question whether there is snow up to the call that draws it. The last four bytes lead to the function
    private const string Signature = "48 83 B8 78 6C 00 00 FF 0F 84 ?? ?? ?? ?? 48 8D B0 78 6C 00 00 48 8B 85 E8 0F 00 00 F3 0F 6F 00 66 0F 7F 85 30 0A 00 00 C6 85 86 10 00 00 01 48 8D 95 30 0A 00 00 48 89 F1 E8 ?? ?? ?? ?? 90 C6 85 86 10 00 00 01 48 8D 95 70 06 00 00 48 89 F1 4C 8B 85 D0 0F 00 00 4C 8B 8D 70 0F 00 00 E8 ?? ?? ?? ??";
    private const int Lead = 95;
    private CodePatch? _patch;
    private bool _tried;
    private nint _site;

    /// <summary>What went wrong, or null.</summary>
    public string? Wrong { get; private set; }

    /// <summary>Whether the game's snow is in the way at a moment: with the Christmas town up, in the same minutes in which this addon's own weather has gone. Live = how many seconds the game's show has been going on.</summary>
    public static bool InTheWay(Town? town, double time, double? live) => town is { Festive: true } && (Weather.Quiet(time) > 0.5f || live is { } since && Weather.Dimmed(since) > 0.5f);

    /// <summary>Leaves the snow out, or gives it back. Call it every frame. Returns what happened when something changed, for the log.</summary>
    public string? Keep(GameMemory mem, bool hide)
    {
        if (!mem.Available || hide == (_patch != null) || Wrong != null) return null;
        if (!hide) { Dispose(); return "as in the game"; }
        if (!_tried)
        {
            _tried = true;
            var found = mem.Resolve("roottownweather.snowfall", Signature);
            Span<byte> b = stackalloc byte[4];
            if (found == 0 || mem.ReadBytes((nint)(found + Lead), b) != 4) return Wrong = "not found";
            _site = (nint)(found + Lead + 4 + BitConverter.ToInt32(b));
        }
        _patch = mem.PatchCode(_site, [0x41, 0x57], [0xC3, 0x90]);       // push r15 becomes ret: nothing was done yet, and nobody asks what came of it
        return _patch == null ? Wrong = "not changed" : "left out for the fireworks";
    }

    public void Dispose()
    {
        _patch?.Dispose();
        _patch = null;
    }
}
