using System.Runtime.InteropServices;
using AddOnsMenuEntry;
using ChaosGate;

namespace RootTownWeather;

public sealed class Config
{
    public bool On { get; set; } = true;
    public bool Signs { get; set; } = true;
    /// <summary>Whether Mac Anu was the Christmas one when the player was last there; null = not seen yet.</summary>
    public bool? Winter { get; set; }
    /// <summary>No white flash over the whole screen in areas with thunder weather.</summary>
    public bool NoFlash { get; set; } = true;
    /// <summary>The digital clock under the map.</summary>
    public bool Clock { get; set; } = true;
    /// <summary>The clock only shows with the game's main menu.</summary>
    public bool ClockInMenu { get; set; }
    /// <summary>What the clock shows: 0 The World Time, 1 the time of the player's PC, 2 the server's (US Eastern).</summary>
    public int ClockTime { get; set; }
    /// <summary>How loud this addon's own sounds are, in percent: rain, thunder, bell and fireworks.</summary>
    public int Volume { get; set; } = 100;
    /// <summary>From before there was Volume: 1 loud, 2 off, 3 quiet.</summary>
    public int Fireworks { get; set; }
    /// <summary>How it looks on this screen, never which weather there is. The first three: 0 all of it, 1 less, 2 none; the nights: 0 dark, 1 brighter.</summary>
    public int Falling { get; set; }
    public int NightLights { get; set; }
    public int Lightning { get; set; }
    public int Nights { get; set; }
    /// <summary>Where the middle of the clock was dragged to, in percent of the screen; null = under the map.</summary>
    public float? ClockX { get; set; }
    public float? ClockY { get; set; }
}

// Weather in the root towns, seen only by the player who has the addon. What it is follows from the time alone (Weather.cs), Sky.cs builds it,
// and the game draws it in its own world (GameSky.cs). Carmina Gadelica always has night; the other towns have day and night (Clock.cs), for which
// Air.cs works out what their colours are multiplied with and Tone.cs gives them to the game. Mac Anu has weather of its own while the game shows its
// Christmas version (Christmas.cs), and goes back to the usual one when that is gone.
public sealed class Plugin : IChaosPlugin
{
    private const string Title = "Root Town - Weather and Time";
    /// <summary>The blue bar over a page of the game's menu has room for about 23 letters and knows only letters and digits.</summary>
    private const string MenuTitle = "Town Weather and Time";
    private PluginContext _ctx = null!;
    private Config _config = new();
    private AddOnsEntry? _entry;
    private readonly GameSky _game = new();
    private readonly Sky _sky = new();
    private readonly Tone _tone = new();
    private readonly Thunder _thunder = new();
    private readonly Far _far = new();
    private readonly HashSet<string> _farSaid = [];
    private readonly Bell _bell = new();
    private readonly Rumble _rumble = new();
    private readonly Crackle _crackle = new();
    private readonly Rain _rain = new();
    private readonly MapClock _clock = new();
    private bool _clockBroken;
    private double? _clockMoved;
    private readonly Clouds _clouds = new();
    private readonly Snowfall _snowfall = new();
    private readonly Berth _berth = new();
    private (bool On, long Turn) _showsFor;
    private double[] _shows = [];
    private bool _theirs;                                                 // the game has its own fireworks on, as far as the log knows
    private uint _seen;
    private double _seenAt = double.NegativeInfinity;
    private string? _toneSaid;
    private double _decoratedAt = double.NegativeInfinity;
    private int _decorated = -1;
    private string? _said;
    private bool _broken;
    /// <summary>The root town that the player is in, also while its weather is off.</summary>
    private Town? _here;

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _config = _ctx.LoadConfig<Config>() ?? new Config();
        _entry = new AddOnsEntry("RootTownWeather", MenuTitle, () =>
        [
            $"Weather\t{AddOnsEntry.OnOff(_config.On)}\tIn the root towns",
            $"Constellations\t{AddOnsEntry.OnOff(_config.Signs)}\tElement symbols, in Carmina",
            $"Clock\t{ClockText}\t{ClockHelp}",
            $"Clock time\t{ClockTimeText}\t{(_config.ClockTime == 1 ? "Your PC's own time" : _config.ClockTime == 2 ? "US Eastern" : "The World Time, the towns' own")}",
            $"Thunder flash\t{AddOnsEntry.OnOff(!_config.NoFlash)}\tWhite screen at lightning in thunder areas",
            $"Sound volume\t{VolumeText}\tRain, thunder, bell, fireworks. Left is quieter",
            $"Rain and snow\t{Much[Of(_config.Falling, 3)]}\tHow much of it comes down on your screen",
            $"Lightning\t{Soft[Of(_config.Lightning, 3)]}\tHow bright it lights up a root town",
            $"Night lights\t{Soft[Of(_config.NightLights, 3)]}\tGlow of lamps, windows, shops and the gate",
            $"Nights\t{Darkness[Of(_config.Nights, 2)]}\tHow dark the towns get at night",
            $"Back to default\t{(IsDefault ? "All at default" : "Press to reset")}\tAll of this page",
        ], (option, step) => { if (option == 5) StepVolume(step); else Change(option); });
        _ctx.Update += OnUpdate;
    }

    public void Dispose()
    {
        _entry?.Dispose();
        _ctx.Update -= OnUpdate;
        if (_clockMoved != null) Save();
        _game.Await(null);                                                // before anything that it uses goes
        _bell.Dispose();
        _rumble.Dispose();
        _crackle.Dispose();
        _rain.Dispose();
        _clock.Dispose();
        _thunder.Dispose();
        _far.Dispose();
        _clouds.Dispose();
        _snowfall.Dispose();
        _berth.Dispose();
        _tone.Dispose();
        _game.Dispose();
    }

    private System.Numerics.Vector2? ClockAt => _config.ClockX is { } x && _config.ClockY is { } y && float.IsFinite(x) && float.IsFinite(y) ? new(x, y) : null;
    private string ClockText => !_config.Clock ? "Off" : _config.ClockInMenu ? "Only in the menu" : "On";
    private string ClockHelp => _config is { Clock: true, ClockInMenu: true } ? "Under the map, with the main menu" : "A digital clock under the map";
    // On, only in the menu, off
    private void NextClock(int step)
    {
        var next = ((!_config.Clock ? 2 : _config.ClockInMenu ? 1 : 0) + step + 3) % 3;
        (_config.Clock, _config.ClockInMenu) = (next != 2, next == 1);
    }
    private string ClockTimeText => _config.ClockTime switch { 1 => "Local Time", 2 => "Server Time", _ => "TWT" };
    // On top of the game's own volume for effects. The page of the game's menu knows only text, so there the slider is made of it
    private const int Loudest = 200, VolumeStep = 10;
    private int Volume => Math.Clamp(_config.Volume, 0, Loudest);
    private string VolumeText => Volume == 0 ? "Off" : $"{Volume}% {new string('|', (Volume + VolumeStep - 1) / VolumeStep).PadRight(Loudest / VolumeStep, '.')}";
    private void SetVolume(int to)
    {
        lock (_gate)
        {
            to = Math.Clamp(to, 0, Loudest);
            if (to == _config.Volume) return;
            _config.Volume = to;
            Save();
        }
    }
    // It stops at both ends
    private void StepVolume(int step) => SetVolume((step > 0 ? Volume / VolumeStep + 1 : (Volume + VolumeStep - 1) / VolumeStep - 1) * VolumeStep);
    private static readonly string[] Much = ["Full", "Light", "Off"], Soft = ["Full", "Soft", "Off"], Darkness = ["Dark", "Brighter"];
    private static int Of(int value, int many) => Math.Clamp(value, 0, many - 1);
    private static int Next(int value, int many, int step) => (Of(value, many) + step + many) % many;
    // What was chosen for how it looks, given to the sky before it is drawn
    private void Graphics() => (_sky.FallMuch, _sky.FlashMuch, _sky.GlowMuch) = (Of(_config.Falling, 3) switch { 0 => 1, 1 => 0.35f, _ => 0 }, Of(_config.Lightning, 3) switch { 0 => 1, 1 => 0.35f, _ => 0 }, Of(_config.NightLights, 3) switch { 0 => 1, 1 => 0.5f, _ => 0 });
    private Shade ShadeOf(Town town, Air air, float flash = 0) => air.Shade(town, flash).For(_sky.GlowMuch, _config.Nights == 1, air.Hour.Night);
    private bool IsDefault => _config.On && _config.Signs && _config.NoFlash && _config.Clock && !_config.ClockInMenu && _config.ClockTime == 0 && _config.Volume == 100 && (_config.Falling, _config.Lightning, _config.NightLights, _config.Nights) == (0, 0, 0, 0) && ClockAt == null;

    private void Change(int option)
    {
        lock (_gate)
        {
            if (option == 0) _config.On = !_config.On;
            else if (option == 1) _config.Signs = !_config.Signs;
            else if (option == 2) NextClock(1);
            else if (option == 3) _config.ClockTime = (Math.Clamp(_config.ClockTime, 0, 2) + 1) % 3;
            else if (option == 4) _config.NoFlash = !_config.NoFlash;
            else if (option == 5) { StepVolume(1); return; }
            else if (option == 6) _config.Falling = Next(_config.Falling, 3, 1);
            else if (option == 7) _config.Lightning = Next(_config.Lightning, 3, 1);
            else if (option == 8) _config.NightLights = Next(_config.NightLights, 3, 1);
            else if (option == 9) _config.Nights = Next(_config.Nights, 2, 1);
            else if (option == 10) _config = new() { Winter = _config.Winter };   // that one is what was seen, no setting
            Save();
        }
    }

    private void Save()
    {
        try { _ctx.SaveConfig(_config); }
        catch (Exception e) { _ctx.Log.Error(e, "settings could not be saved"); }
    }

    /// <summary>Whether Mac Anu was the Christmas one when the player last saw it; before that, by the date (it stays until the middle of January 2027).</summary>
    private bool Winter => _config.Winter ?? DateTime.UtcNow < new DateTime(2027, 1, 15);
    private Action? _first;
    private int _entered;
    private double _enteredAt = double.NegativeInfinity;
    private Air AirOf(Town town, double time) => Air.At(town, time, null, 0, town.Number == Towns.MacAnu.Number ? _game.Show(_ctx.Memory) : null);

    // The game's own picture may be drawn on another thread than the overlay's
    private readonly object _gate = new();
    private void OnUpdate()
    {
        if (!Monitor.TryEnter(_gate)) return;                             // never wait for the game here, it might be waiting for the overlay
        try { Update(); Clock(); }
        finally { Monitor.Exit(_gate); }
    }

    // On its own too: it goes on while the weather is off, and in fields and dungeons
    private void Clock()
    {
        if (_clockBroken || !_game.Works) return;                         // another game version has these things in other places
        try
        {
            if (_clock.Install(_ctx.Memory) is { } said) _ctx.Log.Info($"the clock in fields and dungeons: {said}");
            if (_broken) _game.Look(_ctx.Memory, _ctx.Game.Time);         // else it was just asked
            if (_config.Clock) _clock.Other?.Look(_ctx.Game.Time);
            // written down once it is let go, not at every step of the way
            if (_clockMoved is { } since && !(_ctx.Game.Time - since is >= 0 and < 0.5)) { _clockMoved = null; Save(); }
            _clock.Update(_ctx.Memory, _game.Here(_ctx.Game.Time), _ctx.Game.Time, _config.Clock, _config.ClockInMenu, _ctx.Game.OverlayMenuOpen);
        }
        catch (Exception e) { StopClock(e); }
    }

    private void StopClock(Exception e)
    {
        _clockBroken = true;
        _ctx.Log.Error(e, "the clock stopped");
    }

    // Called by the game while it draws the first picture of a town: without it, the sky and the lights came a picture or two later
    private readonly HashSet<int> _strange = [];                          // towns that weren't the ones this addon knows when last seen
    private void OnFirstPicture()
    {
        if (!Monitor.TryEnter(_gate, 100)) return;
        try
        {
            if (_broken || !_config.On || !_game.Works) return;
            var (number, camera, festive) = _game.Read(_ctx.Memory);
            if (camera == null || Towns.Of(number, festive || number == Towns.MacAnu.Number && Winter) is not { } town || town.Cycle && !_tone.Works) return;
            var time = Now;
            // The game first goes through the whole town and works out the colours of its parts after that, so this still counts for the same picture
            Graphics();
            if (town.Cycle) _tone.Set(town, AirOf(town, time) is var now ? ShadeOf(town, now, _sky.Flash(town, time, now)) : default);
            else if (town.ShipLight != null) _tone.Watch(town);
            if (_strange.Contains(town.Key)) return;
            _sky.Ships.Clear();
            if (town.Canals) _sky.Ships.AddRange(Sky.Gondolas);
            if (town.Festive) _sky.Bulbs = _game.Decorations(_ctx.Memory);
            var step = _game.Step;
            (time, _sky.Step) = _pace.At(step, time);
            _sky.Draw(town, camera, time, AirOf(town, time), _config.Signs);
            _game.Hang(town.Number, CollectionsMarshal.AsSpan(_sky.Corners), step, _sky.Bright);
        }
        catch (Exception e)
        {
            _broken = true;
            try { _tone.Off(); _game.TakeDown(); _ctx.Log.Error(e, "the weather stopped"); } catch { }      // nothing may get out into the game
        }
        finally { Monitor.Exit(_gate); }
    }

    private readonly Pace _pace = new();

    // The first sky takes a while, as .NET has to make its code ready then. So one of each town is made before, beside the game
    private bool _warm;
    private void WarmUp()
    {
        if (_warm) return;
        _warm = true;
        Task.Run(() =>
        {
            try
            {
                var (sky, now) = (new Sky(), Now);
                sky.Bulbs = [new(new(0, 900, 300), true)];
                sky.Ships.Add(new(200, 900, 300));
                var camera = new Camera { Eye = new(0, 0, 200), Ahead = System.Numerics.Vector3.UnitY, Right = System.Numerics.Vector3.UnitX, Up = System.Numerics.Vector3.UnitZ, Wide = 0.6f, High = 0.5f };
                foreach (var town in Towns.All.Append(Towns.MacAnuAtChristmas)) foreach (Look look in Enum.GetValues<Look>()) if (town.Can(look))
                {
                    var air = Air.At(town, now, look, 3);
                    if (town.Cycle) air.Shade(town);
                    sky.Draw(town, camera, now, air, true);
                }
            }
            catch { }                                                     // then it is only slower
        });
    }

    // When Carmina's fireworks are, for its airship and for other addons
    private void Shows()
    {
        var key = (_config.On && !_broken, (long)Math.Floor(Now / Weather.Turn));
        if (key == _showsFor) return;
        _showsFor = key;
        _berth.Tell(_shows = key.Item1 ? Weather.Shows(Towns.Carmina, Now) : []);
    }

    private void Update()
    {
        // On its own: it has nothing to do with the towns, nor with whether their weather is on
        if (_thunder.Keep(_ctx.Memory, _config.NoFlash) is { } flash) _ctx.Log.Info($"the screen flash of thunder: {flash}");
        if (_clouds.Keep(_ctx.Memory, _config.On && !_broken) is { } clouds) _ctx.Log.Info($"Dun Loireag's clouds: {clouds}");
        Shows();
        if (_broken) { _snowfall.Keep(_ctx.Memory, false); _far.Keep(_ctx.Memory, false); _berth.Keep(_ctx.Memory, false); return; }
        try
        {
            if (_game.Install(_ctx.Memory) is { } said)
            {
                _said = said;
                _ctx.Log.Info($"weather in the root towns: {said}");
                if (!_game.Works) _ctx.Notify(Title, "This game version is different, so the towns stay as they are. The addon needs an update.", NotifyKind.Error);
            }
            if (!_game.Works) return;
            if (_tone.Install(_ctx.Memory) is { } tone) _ctx.Log.Info($"day and night: {_toneSaid = tone}");
            var (number, camera, festive) = _game.Look(_ctx.Memory, _ctx.Game.Time);
            if (camera == null) _enteredAt = double.NegativeInfinity;
            else if (double.IsNegativeInfinity(_enteredAt) || number != _entered) (_entered, _enteredAt) = (number, _seenAt = _ctx.Game.Time);
            if (camera != null && number == Towns.MacAnu.Number)
            {
                // The game may say a moment after the town itself that it is the Christmas one
                if (!festive && Winter && _ctx.Game.Time - _enteredAt < 1) festive = true;
                else if (festive != Winter) { _config.Winter = festive; Save(); }
            }
            _here = camera != null ? Towns.Of(number, festive) : null;
            if (_here is { Slum: true }) { if (Slum.Picked == 0) Slum.Picked = Now; Grass.Ask(Path.GetDirectoryName(Environment.ProcessPath)); }
            if (_snowfall.Keep(_ctx.Memory, _config.On && Snowfall.InTheWay(_here, Now, _here is { Festive: true } ? _game.Show(_ctx.Memory) : null)) is { } snow) _ctx.Log.Info($"the game's own snow in Mac Anu: {snow}");
            var town = _config.On ? _here : null;
            if (_far.Keep(_ctx.Memory, town != null) is { } far && _farSaid.Add(far)) _ctx.Log.Info($"banners and the like in the root towns: {far}");
            var time = Now;
            if (town == null || town.ShipLight == null) _berth.Keep(_ctx.Memory, false);
            if (town == null || town.Cycle && !_tone.Works)
            {
                _game.TakeDown();
                if (_here == null && _config.On) { _game.Await(_first ??= OnFirstPicture); WarmUp(); }
                _tone.Off();
                return;
            }
            var air = AirOf(town, time);
            var theirs = town.Number == Towns.MacAnu.Number ? _game.Show(_ctx.Memory) : null;
            if (theirs != null != _theirs) _ctx.Log.Info($"the game's fireworks in Mac Anu: {((_theirs = theirs != null) ? $"seen, {theirs:0.0} s after their start" : "over")}");
            Graphics();
            _sky.Ships.Clear();
            if (!town.Cycle)
            {
                if (town.ShipLight != null) _tone.Watch(town);
                else _tone.Off();
            }
            else
            {
                _tone.Set(town, ShadeOf(town, air, _sky.Flash(town, time, air)));
                // Only when the game draws the town as this addon knows it, and not a version of it for some event
                var seen = _tone.Seen;
                if (seen != _seen) (_seen, _seenAt) = (seen, _ctx.Game.Time);
                if (_ctx.Game.Time - _seenAt is > 0.08 and < 0.3) _tone.Afresh(_ctx.Game.Time);      // it may just show the last picture's parts again
                if (_ctx.Game.Time - _seenAt > 0.25) { _strange.Add(town.Key); _game.TakeDown(); return; }
                _strange.Remove(town.Key);
            }
            if (town.ShipLight is { } front)
            {
                _tone.Moving(front, _ctx.Game.Time, _sky.Ships);
                if (_berth.Keep(_ctx.Memory, Berth.Wanted(_shows, time)) is { } ship) _ctx.Log.Info($"Carmina's airship: {ship}");
            }
            var loud = Volume / 100f;
            if (town.Canals) _bell.Hear(Hour.At(time), camera!, loud);
            if (town.Relic) { if (air.Much(Look.Storm) is > 0 and var over) _rumble.Hear(time, camera!, loud * over, Lia.Strikes); }
            else if (town.Slum)
            {
                if (air.Much(Look.Storm) is > 0 and var near) _rumble.Hear(time, camera!, loud * 0.8f * near, Slum.Strikes);
                if (Grass.Said is { } read && _farSaid.Add(read)) _ctx.Log.Info($"the Mad Grass: {read}");
            }
            else if (air.Much(Look.Storm) is > 0 and var storm) _rumble.Hear(time, camera!, loud * storm * (air.Under ? 1 : 0.6f));
            _rain.Hear(time, camera!, Patter.Much(town, air) * loud);
            if (town.Fires != null && (air.Now == Look.Fireworks || air.Was == Look.Fireworks && air.Part < 1) || air.Much(Look.SquareFireworks) > 0.3f) _crackle.Hear(town, air, time, camera!, loud);
            if (town.Festive && !(_ctx.Game.Time - _decoratedAt is >= 0 and var ago && ago < (_ctx.Game.Time - _enteredAt < 3 ? 0.1 : 1)))
            {
                // read once a second, more often at first, as the game puts them up a moment after the town
                (_decoratedAt, _sky.Bulbs) = (_ctx.Game.Time, _game.Decorations(_ctx.Memory));
                if (_decorated != _sky.Bulbs.Count) _ctx.Log.Info($"Christmas in Mac Anu: {_sky.Bulbs.Count} lights");
                _decorated = _sky.Bulbs.Count;
            }
            if (_game.Ready) return;
            var step = _game.Step + 1;
            (time, _sky.Step) = _pace.At(step, time);
            _sky.Draw(town, camera!, time, air, _config.Signs);
            _game.Hang(town.Number, CollectionsMarshal.AsSpan(_sky.Corners), step, _sky.Bright);
        }
        catch (Exception e)
        {
            _broken = true;                                               // not again with every picture
            _tone.Off();
            _game.TakeDown();
            _ctx.Log.Error(e, "the weather stopped");
        }
    }

    private static double _ahead;                                         // only the tests set it, to be at another day
    private static double Now => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds + _ahead;

    public void Draw()
    {
        if (_clockBroken) return;
        try
        {
            if (_clock.Draw(Now, _ctx.Game.Time, _config.ClockTime, ClockAt, _ctx.Game.OverlayMenuOpen) is { } to)
                (_config.ClockX, _config.ClockY, _clockMoved) = (to.X, to.Y, _ctx.Game.Time);
        }
        catch (Exception e) { StopClock(e); }
    }

    public void DrawSettings()
    {
        var on = _config.On;
        if (Ui.Checkbox("Weather in the root towns", ref on)) Change(0);
        var signs = _config.Signs;
        if (Ui.Checkbox("Constellations now and then (Carmina)", ref signs)) Change(1);
        if (Ui.Button("Digital clock under the map: " + ClockText)) Change(2);
        if (Ui.Button("Clock time: " + ClockTimeText)) Change(3);
        if (ClockAt == null) Ui.TextWrapped("While this menu is open, the clock can be dragged anywhere.");
        else if (Ui.Button("Clock back under the map")) { (_config.ClockX, _config.ClockY) = (null, null); Save(); }
        var volume = Volume;
        if (Ui.SliderInt("Sound volume", ref volume, 0, Loudest, "%d%%")) SetVolume(volume);
        Ui.TextWrapped("For rain, thunder, bell and fireworks of this addon. The game's effects volume counts too.");
        if (Ui.Button("Rain and snow: " + Much[Of(_config.Falling, 3)])) Change(6);
        if (Ui.Button("Lightning: " + Soft[Of(_config.Lightning, 3)])) Change(7);
        if (Ui.Button("Night lights: " + Soft[Of(_config.NightLights, 3)])) Change(8);
        if (Ui.Button("Nights: " + Darkness[Of(_config.Nights, 2)])) Change(9);
        var flash = !_config.NoFlash;
        if (Ui.Checkbox("Screen flash in areas with thunder", ref flash)) Change(4);
        if (_thunder.Wrong != null) Ui.TextWrapped($"The flash could not be turned off: {_thunder.Wrong}.");
        if (Ui.Button("Back to default")) Change(6);
        Ui.TextWrapped(_said != null && !_game.Works ? $"Not working: {_said}. The game is unchanged."
            : _said == null ? "Waiting for the game..."
            : _toneSaid != null && !_tone.Works ? $"Only Carmina Gadelica has weather: day and night could not be added ({_toneSaid})."
            : "Only you see it, and everyone with the addon has the same weather at the same time.");
    }
}
