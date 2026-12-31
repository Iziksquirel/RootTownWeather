using System.Numerics;
using ChaosGate;

namespace RootTownWeather;

/// <summary>
/// A digital clock under the game's map, with The World's time (TWT, the root towns' own, the same as on Mac Anu's clock tower), the player's local time, or the server's time (US Eastern). It goes with the map: as large as that is set,
/// faded when it fades, hidden when the player hides it. In a boss's room and in the Lost Ground its digits scramble into other digits and letters, like a boss's HP in the first .hack games.
/// While ChaosGate's menu is open it can be dragged anywhere, like the pieces of Custom HUD; until then it stays under the map, also under the one that Area Map draws.
/// </summary>
internal sealed class MapClock : IDisposable
{
    // The menus' object: in a field or dungeon at +80h, in a town the town's object itself
    private const int Field = 0x80, Kind = 0x70, Place = 0x78, Room = 0x748, RoomKind = 0x749;
    private const int Fade = 0x502C, Size = 0x5190, Menu = 0x51BA, List = 0x51A4, Wide = 0x5379, Page = 0x5384, Hidden = 0x53B0, HiddenField = 0x53B4, HiddenDungeon = 0x53B8;
    private const int From = Fade, Length = HiddenDungeon + 4 - From;
    // The map on the menus' canvas of 512 x 448: 340 to 500 and 32.67 to 219.33, all made smaller towards the upper right corner
    private const float Middle = 420, Under = 219.33f, Gap = 8, ListAt = 227.33f, ListRow = 16;

    // A town's map is another one, narrower, further left and lower: 341 to 481, and down to 229.5
    private const float TownMiddle = 411.2f, TownUnder = 229.5f;

    private readonly FieldWatch _field = new();
    private readonly byte[] _menu = new byte[Length];
    private float _shown;
    private bool _wide, _odd, _town;
    private float _size = 1, _rows, _fade;
    private double _last;

    public string? Install(GameMemory mem) => _field.Install(mem);

    /// <summary>Whether the clock is scrambled right now.</summary>
    public bool Odd => _odd;
    /// <summary>How much of it is seen, 0 to 1.</summary>
    public float Shown => _shown * _fade;

    /// <summary>Looks where the player is. town: the root town's object while the game draws one, else 0. inMenu: only show it with the game's main menu, and while it can be dragged (drag).</summary>
    public void Update(GameMemory mem, nint town, double now, bool on, bool inMenu = false, bool drag = false)
    {
        var step = (float)Math.Clamp(now - _last, 0, 0.1) / 0.15f;
        _last = now;
        var field = _field.Now(now);
        var menu = town != 0 ? town : field != 0 ? field + Field : 0;
        if (!on || menu == 0 || mem.ReadBytes(menu + From, _menu) != Length) { _shown = 0; return; }
        T Of<T>(int at) where T : unmanaged => System.Runtime.InteropServices.MemoryMarshal.Read<T>(_menu.AsSpan(at - From));
        _fade = Math.Clamp(Of<int>(Fade) / 128f, 0, 1);
        _size = Of<float>(Size) is >= 0.25f and <= 2 and var size ? size : 1;
        _wide = Of<byte>(Wide) == 1;
        // The game can show a list of its own right under the map; the clock goes below it
        _rows = 0;
        if ((Of<byte>(List) & 1) != 0) for (var i = 0; i < 10; i++) if (Of<ushort>(List + 2 + 2 * i) != 0) _rows++;
        _town = town != 0;
        long kind = 0;
        if (town == 0) mem.Read(field + Kind, out kind);
        _odd = town == 0 && IsOdd(mem, field, kind);
        // The right stick (or the map's key) turns the map off and on, and each kind of place has its own count for that; a field has two maps before it is off.
        // With Area Map it brings up that one's big map instead, so there is always a map for the clock to go with
        var off = town != 0 ? Of<int>(Hidden) == 1 : kind == 1 ? Of<int>(HiddenDungeon) == 1 : Of<int>(HiddenField) == 2;
        if (off && Other is { Big: true }) off = false;
        // Menus would lie under it, so it goes while one is open. And it goes with the map when the player hides that.
        // Or the other way round, if the player wants that: only with the main menu, but always then, also when the map is hidden. The menu's list is on the left. Its pages (Items, Status...) reach further to the right, so it goes there
        var open = Of<ushort>(Menu) is 1 or 2;
        if (inMenu) _fade = 1;
        _shown = Math.Clamp(_shown + ((inMenu ? !drag && !(open && Of<byte>(Page) == 0xFF) : off || open) ? -step : step), 0, 1);
    }

    /// <summary>A boss's room, or the Lost Ground (Hidden Forbidden Holy Ground).</summary>
    private static bool IsOdd(GameMemory mem, nint field, long kind)
    {
        if (kind == 2) return true;                                       // 0 a field, 1 a dungeon, 2 the Holy Ground
        Span<byte> room = stackalloc byte[2];
        return kind == 1 && mem.Read<nint>(field + Place, out var place) && place > 0x10000 && mem.ReadBytes(place + Room, room) == 2
            && room[0] == 2 && room[1] == 2;                              // the room is known; it is the arena behind the boss's door
    }

    // Seven strokes of a digit: top, upper right, lower right, bottom, lower left, upper left, middle
    private static readonly byte[] Digits = [0b0111111, 0b0000110, 0b1011011, 0b1001111, 0b1100110, 0b1101101, 0b1111101, 0b0000111, 0b1111111, 0b1101111];
    // Letters that can't be taken for a digit: A C E F H J L P U b d n r t y
    private static readonly byte[] Letters = [119, 57, 121, 113, 118, 30, 56, 115, 62, 124, 94, 84, 80, 120, 110];
    private static readonly string[] Junk = ["XR", "KM", "--", "?W", "#%", "//", "&!", "ZQ"];

    /// <summary>What the clock shows: hours, minutes and which half of the day.</summary>
    public static (int Hour, int Minute, bool Afternoon) Face(double time) => Face((int)(Sky.TownTime(time) * 60 + 1e-6));
    private static (int Hour, int Minute, bool Afternoon) Face(int minutes)
    {
        minutes %= 1440;
        return ((minutes / 60 + 11) % 12 + 1, minutes % 60, minutes >= 720);
    }

    /// <summary>The server's time: US Eastern, an hour more from the second Sunday of March to the first of November, both at 2 at night. Worked out here, as not every PC has the time zones by name (Wine).</summary>
    public static DateTime Eastern(DateTime utc)
    {
        static DateTime Sunday(int year, int month, int day) { var d = new DateTime(year, month, day); return d.AddDays((7 - (int)d.DayOfWeek) % 7); }   // the first one from that day on
        var summer = utc >= Sunday(utc.Year, 3, 8).AddHours(7) && utc < Sunday(utc.Year, 11, 1).AddHours(6);
        return utc.AddHours(summer ? -4 : -5);
    }

    private static uint Mix(long a, int b)
    {
        var x = (ulong)a * 0x9E3779B97F4A7C15 + (ulong)(b + 1) * 0xD6E8FEB86659FD93;
        x = (x ^ x >> 32) * 0xD6E8FEB86659FD93;
        return (uint)(x >> 32);
    }

    private static readonly Vector2[] Stroke = new Vector2[6], Edge = new Vector2[8];

    /// <summary>The map that Area Map draws in place of the game's, if there is one.</summary>
    public OtherMap? Other { get; set; }
    private Vector2 _handle = new(float.NaN);

    /// <summary>time: for the towns' time. which: 0 for that, 1 for the player's local time, 2 for the server's time. at: where its middle was dragged to, in percent of the screen, or null.
    /// drag: whether it can be dragged now. Returns the new middle when it was.</summary>
    public Vector2? Draw(double time, double now, int which = 0, Vector2? at = null, bool drag = false)
    {
        var a = Shown;
        if (a < 0.01f) return null;
        var screen = Ui.DisplaySize;
        if (screen.X < 100 || screen.Y < 100) return null;
        // The picture keeps its shape within the window
        var (width, height) = (screen.X, screen.Y);
        var shape = _wide ? 16 / 9f : 4 / 3f;
        if (width / height > shape) width = height * shape; else height = width / shape;
        var (right, top) = ((screen.X + width) / 2, (screen.Y - height) / 2);
        var (kx, ky) = (_size * width / 512 * (_wide ? 0.75f : 1), _size * height / 448);
        var from = MathF.Max((_town ? TownUnder : Under) * ky + MathF.Max(Gap * ky, height / 900 * 6), _rows > 0 ? (ListAt + _rows * ListRow + 2) * ky : 0);   // clear of small maps too
        var u = ky * 1.12f;                                               // small maps still get digits that can be read
        u = MathF.Max(u, height / 900 * 0.95f);
        var (w, h) = (106 * u, 34 * u);
        var middle = MathF.Min(right - (512 - (_town ? TownMiddle : Middle)) * kx, right - w / 2 - 2);
        Vector2 size = new(MathF.Round(w), MathF.Round(h)), p = new(MathF.Round(middle - w / 2), MathF.Round(top + from));
        if (at is { } to) p = to * screen / 100 - size / 2;
        else if (Other?.Square(screen) is { } map)
        {
            // Right below that map (and what it lists there, about as high as its caption), or above it when it stands at the foot of the screen
            var gap = MathF.Max(Gap * ky, height / 900 * 6);
            var below = map.At.Y + map.Side + gap + _rows * map.Side * 0.11f;
            p = new(map.At.X + (map.Side - size.X) / 2, below + size.Y <= screen.Y ? below : map.At.Y - gap - size.Y);
        }
        Vector2 Inside(Vector2 x) { x = Vector2.Clamp(x, Vector2.Zero, Vector2.Max(Vector2.Zero, screen - size)); return new(MathF.Round(x.X), MathF.Round(x.Y)); }
        p = Inside(p);
        Vector2? moved = null;
        if (!drag) _handle = new(float.NaN);
        else if (Handle(p, size) is var seen && seen != p) moved = ((p = Inside(seen)) + size / 2) / screen * 100;
        var q = p + size;

        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(screen, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        var open = Ui.Begin("###RootTownWeather.clock", (WindowFlags)0x313AB);   // no frame, mouse, keyboard, saved place or background
        Ui.PopStyleVar(1);
        if (open) Paint(p, q, u, a, which switch { 1 => Face((int)DateTime.Now.TimeOfDay.TotalMinutes), 2 => Face((int)Eastern(DateTime.UtcNow).TimeOfDay.TotalMinutes), _ => Face(time) }, which switch { 1 => "LT", 2 => "ST", _ => "TWT" }, now);
        Ui.End();
        return moved;
    }

    // An empty window that lies over the clock and is dragged in its place. It is only put somewhere when the clock went there by itself. Returns where it is.
    private Vector2 Handle(Vector2 p, Vector2 size)
    {
        var put = !(Vector2.DistanceSquared(p, _handle) < 0.3f);          // also when it wasn't there before
        Ui.SetNextWindowPos(p, put ? Cond.Always : Cond.Appearing);
        Ui.SetNextWindowSize(size, Cond.Always);
        var open = Ui.Begin("###RootTownWeather.clock.move", WindowFlags.NoDecoration | WindowFlags.NoBackground | WindowFlags.NoSavedSettings | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav);
        _handle = open && !put ? Ui.WindowPos : p;
        if (Vector2.DistanceSquared(p, _handle) < 0.3f) _handle = p;
        if (open)
        {
            ChaosGate.Draw.Rect(_handle, _handle + size, Colors.Accent, 0, 1.5f, true);
            const string text = "Clock: drag to move";
            var high = MathF.Max(11, size.Y * 0.36f);
            ChaosGate.Draw.Text(new(_handle.X, _handle.Y >= high + 3 ? _handle.Y - high - 3 : _handle.Y + size.Y + 3), Colors.Accent, text, Font.Body, high, true);
        }
        Ui.End();
        return _handle;
    }

    private void Paint(Vector2 p, Vector2 q, float u, float a, (int, int, bool) face, string which, double now)
    {
        var look = Looks();
        Vector4 A(Vector4 c, float x) => c with { W = Math.Clamp(x * a, 0, 1) };
        var line = MathF.Max(1, u);
        if (look.Round)
        {
            ChaosGate.Draw.RectFilled(p, q, A(look.Fill, 0.74f), 7 * u);
            ChaosGate.Draw.Gradient(p + new Vector2(7, 1.5f) * u, new(q.X - 7 * u, p.Y + 11 * u), A(look.Shine, 0.34f), A(look.Shine, 0.34f), A(look.Shine, 0), A(look.Shine, 0));
            ChaosGate.Draw.Rect(p, q, A(look.Rim, 0.8f), 7 * u, line);
        }
        else
        {
            var c = 7 * u;
            (Edge[0], Edge[1], Edge[2], Edge[3]) = (new(p.X + c, p.Y), new(q.X - c, p.Y), new(q.X, p.Y + c), new(q.X, q.Y - c));
            (Edge[4], Edge[5], Edge[6], Edge[7]) = (new(q.X - c, q.Y), new(p.X + c, q.Y), new(p.X, q.Y - c), new(p.X, p.Y + c));
            ChaosGate.Draw.Polygon(Edge, A(look.Fill, 0.8f));
            ChaosGate.Draw.Polyline(Edge, A(look.Rim, 0.8f), line, true);
        }
        var (hour, minute, afternoon) = face;
        int[] shown = [hour / 10, hour % 10, minute / 10, minute % 10];
        // Scrambled: another set of digits and letters about every tenth of a second, each at its own moment; between them half-broken ones
        var beat = (long)(now * 11);
        var y = p.Y + 6 * u;
        for (var i = 0; i < 4; i++)
        {
            var x = p.X + (i < 2 ? 9 + 17 * i : 48 + 17 * (i - 2)) * u;
            var strokes = i == 0 && shown[0] == 0 ? 0 : Digits[shown[i]];
            if (!_odd) { Digit(x, y, u, 127, A(look.Light, 0.07f)); Digit(x, y, u, strokes, A(look.Light, 0.98f)); continue; }
            var roll = Mix((long)(now * 11 + i * 0.37), i);
            strokes = (roll & 7) switch { 0 => (int)(roll >> 8 & 127) | 1 << (int)(roll >> 20) % 7, <= 5 => Letters[(roll >> 8) % 15], _ => Digits[(roll >> 8) % 10] };
            var off = (roll >> 16 & 3) == 0 ? new Vector2(((roll >> 18 & 3) - 1.5f) * 1.6f * u, ((roll >> 22 & 3) - 1.5f) * 0.9f * u) : Vector2.Zero;
            var apart = (1.1f + (roll >> 26 & 3) * 0.5f) * u;
            Digit(x + off.X - apart, y + off.Y, u, strokes, A(new(1, 0.12f, 0.25f, 1), 0.55f));
            Digit(x + off.X + apart, y + off.Y, u, strokes, A(new(0.1f, 0.95f, 0.85f, 1), 0.5f));
            Digit(x + off.X, y + off.Y, u, strokes, A(look.Light, (roll & 31) == 5 ? 0.35f : 0.95f));
        }
        var dots = !_odd ? 0.98f : (Mix(beat, 9) & 3) == 0 ? 0.2f : 0.9f;
        foreach (var at in (ReadOnlySpan<float>)[7, 15])
            ChaosGate.Draw.RectFilled(new Vector2(p.X + 43.2f * u, y + at * u - 1.4f * u), new Vector2(p.X + 46 * u, y + at * u + 1.4f * u), A(look.Light, dots));
        var half = !_odd ? afternoon ? "PM" : "AM" : Junk[Mix(beat, 12) % Junk.Length];
        ChaosGate.Draw.Text(new(MathF.Round(p.X + 84 * u), MathF.Round(y + 9.5f * u)), A(look.Light, 0.9f), half, Font.Display, MathF.Round(13 * u));
        if (!_odd) { ChaosGate.Draw.Text(new(MathF.Round(p.X + 84 * u), MathF.Round(y + 0.5f * u)), A(look.Light, 0.62f), which, Font.Display, MathF.Round(8 * u)); return; }
        // and thin torn lines across it
        for (var i = 0; i < 2; i++)
            if (Mix(beat, 20 + i) is var tear && (tear & 1) == 0)
            {
                var at = p.Y + (4 + (tear >> 4) % 25) * u;
                var left = p.X + (3 + (tear >> 10) % 40) * u;
                ChaosGate.Draw.RectFilled(new(left, at), new(MathF.Min(q.X - 3 * u, left + (20 + (tear >> 18) % 40) * u), at + MathF.Max(1, 1.2f * u)), A(i == 0 ? look.Light : new(1, 0.2f, 0.3f, 1), 0.45f));
            }
    }

    // 13 wide and 22 high, leaning a little; the strokes are cut to a point at both ends
    private static void Digit(float x, float y, float u, int strokes, Vector4 colour)
    {
        const float w = 13, h = 22, t = 1.55f, gap = 0.55f;
        Vector2 At(float px, float py) => new(x + (px + (h - py) * 0.07f) * u, y + py * u);
        void Flat(float py)
        {
            var (l, r) = (t + gap, w - t - gap);
            (Stroke[0], Stroke[1], Stroke[2], Stroke[3], Stroke[4], Stroke[5]) = (At(l, py), At(l + t, py - t), At(r - t, py - t), At(r, py), At(r - t, py + t), At(l + t, py + t));
            ChaosGate.Draw.Polygon(Stroke, colour);
        }
        void Up(float px, float from, float to)
        {
            (from, to) = (from + gap, to - gap);
            (Stroke[0], Stroke[1], Stroke[2], Stroke[3], Stroke[4], Stroke[5]) = (At(px, from), At(px + t, from + t), At(px + t, to - t), At(px, to), At(px - t, to - t), At(px - t, from + t));
            ChaosGate.Draw.Polygon(Stroke, colour);
        }
        if ((strokes & 1) != 0) Flat(t);
        if ((strokes & 2) != 0) Up(w - t, t, h / 2);
        if ((strokes & 4) != 0) Up(w - t, h / 2, h - t);
        if ((strokes & 8) != 0) Flat(h - t);
        if ((strokes & 16) != 0) Up(t, h / 2, h - t);
        if ((strokes & 32) != 0) Up(t, t, h / 2);
        if ((strokes & 64) != 0) Flat(h / 2);
    }

    /// <summary>The game's blue, or the colours that Custom HUD shares while it runs ("ChaosGate.HudTheme": 0 = Plate or not, 1 = how much of it is tinted, then accent, edge, plate, tab and line).</summary>
    private static (bool Round, Vector4 Fill, Vector4 Shine, Vector4 Rim, Vector4 Light) Looks()
    {
        static Vector4 Rgb(int c) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, 1);
        var (fill, shine, rim, light) = (Rgb(0x0E3E55), Rgb(0x4CB8D0), Rgb(0xA8E8F4), Rgb(0xD4F8FF));
        if (AppDomain.CurrentDomain.GetData("ChaosGate.HudTheme") is not float[] { Length: 17 } t) return (true, fill, shine, rim, light);
        Vector4 At(int i) => new(t[i], t[i + 1], t[i + 2], 1);
        static Vector4 Bright(Vector4 c) => Vector4.Lerp(c / MathF.Max(0.2f, MathF.Max(c.X, MathF.Max(c.Y, c.Z))), Vector4.One, 0.55f) with { W = 1 };
        var (round, accent) = (t[0] != 0, At(2));
        if (!round) (fill, shine, rim, light) = (Rgb(0x0B0607), Rgb(0x520D13), Rgb(0xA8A49C), Rgb(0xF4EFE6));
        else fill = Rgb(0x16566A);
        if (t[1] == 1) (fill, shine, rim, light) = (Vector4.Lerp(fill, accent, round ? 0.25f : 0.05f), Vector4.Lerp(shine, accent, 0.6f), Vector4.Lerp(rim, accent, 0.55f), Bright(accent));
        if (t[1] == 2) (fill, shine, rim, light) = (At(8), At(11), At(14), Bright(At(14)));
        return (round, fill, shine, rim, light);
    }

    public void Dispose() => _field.Dispose();
}
