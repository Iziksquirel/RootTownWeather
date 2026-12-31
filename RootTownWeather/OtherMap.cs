using System.Numerics;
using System.Text.Json;

namespace RootTownWeather;

/// <summary>ChaosGate's Area Map goes with Custom HUD and puts a map of its own in place of the game's, wherever the player drags it. It tells other addons nothing, so where it is comes from its
/// settings: the place of its upper left corner and its width, in percent of the screen. Only read, never written, and never in the way of someone who writes.</summary>
internal sealed class OtherMap(string home)
{
    private readonly string _on = Path.Combine(home, "plugins.json"), _at = Path.Combine(home, "pluginConfigs", "AreaMap", "config.json");
    private DateTime _onSeen, _atSeen;
    private bool _enabled, _shown = true, _big = true;
    private float _x = 2.5f, _y = 3.5f, _size = 14;                       // where it is until it is moved
    private double _next = double.NegativeInfinity;

    /// <summary>Looks once a second whether something changed.</summary>
    public void Look(double now)
    {
        if (now < _next && _next - now < 2) return;
        _next = now + 1;
        Read(_on, ref _onSeen, root => _enabled = root.TryGetProperty("Enabled", out var list) && list.ValueKind == JsonValueKind.Array
            && list.EnumerateArray().Any(e => e.ValueKind == JsonValueKind.String && e.GetString() == "AreaMap"));
        if (!_enabled) return;
        Read(_at, ref _atSeen, root =>
        {
            bool Yes(string name) => !root.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.False;
            float Of(string name, float low, float high, float usual) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetSingle(out var f) && float.IsFinite(f) ? Math.Clamp(f, low, high) : usual;
            (_shown, _big) = (Yes("Enabled") && Yes("MinimapEnabled"), Yes("Enabled") && Yes("FollowGameMap"));
            (_x, _y, _size) = (Of("MinimapX", 0, 100, 2.5f), Of("MinimapY", 0, 100, 3.5f), Of("MinimapSize", 6, 30, 14));
        });
    }

    private static void Read(string path, ref DateTime seen, Action<JsonElement> take)
    {
        try
        {
            var stamp = File.GetLastWriteTimeUtc(path);                   // the year 1601 if there is none
            if (stamp == seen || stamp.Year < 1980) return;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var json = JsonDocument.Parse(file, new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (json.RootElement.ValueKind == JsonValueKind.Object) take(json.RootElement);
            seen = stamp;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }      // being written right now: again in a second
    }

    /// <summary>Whether it shows a big map of its own as soon as the player turns the game's map off.</summary>
    public bool Big => _enabled && _big;

    /// <summary>The square that it takes up, or null while there is none.</summary>
    public (Vector2 At, float Side)? Square(Vector2 screen)
    {
        if (!_enabled || !_shown) return null;
        var side = MathF.Round(MathF.Min(screen.X * _size / 100, MathF.Min(screen.X, screen.Y)));
        return (Vector2.Clamp(new Vector2(_x, _y) * screen / 100, Vector2.Zero, Vector2.Max(Vector2.Zero, screen - new Vector2(side))), side);
    }
}
