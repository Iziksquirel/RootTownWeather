using System.Buffers.Binary;
using ChaosGate;

namespace RootTownWeather;

/// <summary>Keeps the airships out of the way of Carmina's fireworks. The town's own one already waits about ten seconds at each corner of its round: from some minutes before a show to its end it goes on waiting, at the first corner
/// it reaches that isn't among the fireworks. The addon Living Root Towns has more of them. It reads from Sign when the shows are, and moors its own.</summary>
public sealed class Berth : IDisposable
{
    /// <summary>For other addons: double[], the start and the end of each show that isn't over, in pairs, in seconds since 1970 (UTC). There is always a new array when something changes. Null = none.</summary>
    public const string Sign = "RootTownWeather.Fireworks";
    /// <summary>From how long before a show the airship stays where it stops. From one corner to the next it takes about a minute and a half.</summary>
    public const double Ahead = 5 * 60;
    /// <summary>"dec eax; mov [rsi+0F4h], eax", where the game counts the steps of the airship's stop down (rsi = the airship, its place at +80h).</summary>
    public const long Site = 0x140FCF939;
    private const string Signature = "8B 86 F4 00 00 00 85 C0 0F 84 8F 00 00 00 FF C8 89 86 F4 00 00 00 8B 86 FC 00 00 00 85 C0 0F 85 51 02 00 00";
    private const int In = 14, Long = 8;
    // Counts only at the corner in the southeast (x above 0, y below 0), where the fireworks are, so that it flies on from there:
    //   cmp dword [rsi+84h], 0 / jge past / cmp dword [rsi+80h], 0 / jl past / dec eax / mov [rsi+0F4h], eax / past: jmp back
    private static readonly byte[] Code = [0x83, 0xBE, 0x84, 0, 0, 0, 0, 0x7D, 0x11, 0x83, 0xBE, 0x80, 0, 0, 0, 0, 0x7C, 0x08, 0xFF, 0xC8, 0x89, 0x86, 0xF4, 0, 0, 0, 0xE9, 0, 0, 0, 0];

    private CodePatch? _patch;
    private bool _tried;
    private nint _site, _cave;
    private double[]? _told;
    private string? _wrong;

    /// <summary>Whether the airship should wait now, as far as the time goes.</summary>
    public static bool Wanted(double[] shows, double time)
    {
        for (var i = 0; i + 1 < shows.Length; i += 2) if (time >= shows[i] - Ahead && time < shows[i + 1]) return true;
        return false;
    }

    /// <summary>Tells the other addons when the shows are.</summary>
    public void Tell(double[] shows)
    {
        if (_told != null && _told.AsSpan().SequenceEqual(shows)) return;
        _told = shows;
        AppDomain.CurrentDomain.SetData(Sign, shows.Length > 0 ? shows.Clone() : null);
    }

    /// <summary>Lets the airship go on waiting once it stops, or lets it fly. Returns what happened when something changed, for the log.</summary>
    public string? Keep(GameMemory mem, bool wait)
    {
        if (!mem.Available || wait == (_patch != null) || _wrong != null) return null;
        if (!wait) { Fly(); return "flies again"; }
        if (!_tried)
        {
            _tried = true;
            var found = mem.Resolve("roottownweather.berth", Signature);
            if (found == 0) return _wrong = "its stop was not found, so it keeps flying";
            _site = (nint)(found + In);
            _cave = mem.WriteCodeCave("roottownweather.berth", Code.Length, at =>
            {
                var code = (byte[])Code.Clone();
                BinaryPrimitives.WriteInt32LittleEndian(code.AsSpan(code.Length - 4), checked((int)(_site + Long - (at + code.Length))));
                return code;
            });
            if (_cave == 0) return _wrong = "no room for the code, so it keeps flying";
        }
        var jump = new byte[] { 0xE9, 0, 0, 0, 0 };
        BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(1), checked((int)(_cave - (_site + 5))));
        _patch = mem.PatchCode(_site, [0xFF, 0xC8, 0x89, 0x86, 0xF4], jump);
        return _patch == null ? _wrong = "its stop could not be changed, so it keeps flying" : "waits at its next corner for the fireworks";
    }

    private void Fly()
    {
        _patch?.Dispose();
        _patch = null;
    }

    public void Dispose()
    {
        Fly();
        AppDomain.CurrentDomain.SetData(Sign, null);
        _told = null;
    }
}
