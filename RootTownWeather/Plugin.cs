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
    /// <summary>What the clock shows: 0 The World Time, 1 the time of the player's PC, 2 the server's (US Eastern).</summary>
    public int ClockTime { get; set; }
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
    private readonly MapClock _clock = new();
    private bool _clockBroken;
    private uint _seen;
    private double _seenAt = double.NegativeInfinity;
    private string? _toneSaid;
    private double _decoratedAt = double.NegativeInfinity;
    private (int, int) _decorated;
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
            $"Clock\t{AddOnsEntry.OnOff(_config.Clock)}\tA digital clock under the map",
            $"Clock time\t{ClockTimeText}\t{(_config.ClockTime == 1 ? "Your PC's own time" : _config.ClockTime == 2 ? "US Eastern" : "The World Time, the towns' own")}",
            $"Thunder flash\t{AddOnsEntry.OnOff(!_config.NoFlash)}\tWhite screen at lightning in thunder areas",
            $"Back to default\t{(IsDefault ? "All at default" : "Press to reset")}\tAll of this page",
        ], (option, _) => Change(option));
        _ctx.Update += OnUpdate;
    }

    public void Dispose()
    {
        _entry?.Dispose();
        _ctx.Update -= OnUpdate;
        _game.Await(null);                                                // before anything that it uses goes
        _bell.Dispose();
        _rumble.Dispose();
        _clock.Dispose();
        _thunder.Dispose();
        _far.Dispose();
        _tone.Dispose();
        _game.Dispose();
    }

    private string ClockTimeText => _config.ClockTime switch { 1 => "Local Time", 2 => "Server Time", _ => "TWT" };
    private bool IsDefault => _config.On && _config.Signs && _config.NoFlash && _config.Clock && _config.ClockTime == 0;

    private void Change(int option)
    {
        lock (_gate)
        {
            if (option == 0) _config.On = !_config.On;
            else if (option == 1) _config.Signs = !_config.Signs;
            else if (option == 2) _config.Clock = !_config.Clock;
            else if (option == 3) _config.ClockTime = (Math.Clamp(_config.ClockTime, 0, 2) + 1) % 3;
            else if (option == 4) _config.NoFlash = !_config.NoFlash;
            else if (option == 5) _config = new() { Winter = _config.Winter };   // that one is what was seen, no setting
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
    private Air AirOf(Town town, double time) => Air.At(town, time, null, 0);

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
            _clock.Update(_ctx.Memory, _game.Here(_ctx.Game.Time), _ctx.Game.Time, _config.Clock);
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
            if (town.Cycle) _tone.Set(town, AirOf(town, time).Shade(town));
            else if (town.ShipLight != null) _tone.Watch(town);
            if (_strange.Contains(town.Key)) return;
            _sky.Ships.Clear();
            if (town.Canals) _sky.Ships.AddRange(Sky.Gondolas);
            if (town.Festive) (_sky.Bulbs, _, _sky.Gold) = _game.Decorations(_ctx.Memory);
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
                sky.Bulbs = [new(new(0, 900, 300), true, false)];
                sky.Gold = new(new(0, 700, 20), new(-2, 0, 0), new(0, -2, 0), new(0, 0, 2));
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

    private void Update()
    {
        // On its own: it has nothing to do with the towns, nor with whether their weather is on
        if (_thunder.Keep(_ctx.Memory, _config.NoFlash) is { } flash) _ctx.Log.Info($"the screen flash of thunder: {flash}");
        if (_broken) { _far.Keep(_ctx.Memory, false); return; }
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
            var town = _config.On ? _here : null;
            if (_far.Keep(_ctx.Memory, town != null) is { } far && _farSaid.Add(far)) _ctx.Log.Info($"banners and the like in the root towns: {far}");
            var time = Now;
            if (town == null || town.Cycle && !_tone.Works)
            {
                _game.TakeDown();
                if (_here == null && _config.On) { _game.Await(_first ??= OnFirstPicture); WarmUp(); }
                _tone.Off();
                return;
            }
            var air = AirOf(town, time);
            _sky.Ships.Clear();
            if (!town.Cycle)
            {
                if (town.ShipLight != null) _tone.Watch(town);
                else _tone.Off();
            }
            else
            {
                _tone.Set(town, air.Shade(town, _sky.Flash(town, time, air)));
                // Only when the game draws the town as this addon knows it, and not a version of it for some event
                var seen = _tone.Seen;
                if (seen != _seen) (_seen, _seenAt) = (seen, _ctx.Game.Time);
                if (_ctx.Game.Time - _seenAt > 0.25) { _strange.Add(town.Key); _game.TakeDown(); return; }
                _strange.Remove(town.Key);
            }
            if (town.ShipLight is { } front) _tone.Moving(front, _ctx.Game.Time, _sky.Ships);
            if (town.Canals) _bell.Hear(Hour.At(time), camera!);
            if (air.Much(Look.Storm) is > 0 and var storm) _rumble.Hear(time, camera!, storm * (air.Under ? 1 : 0.6f));
            if (town.Festive && !(_ctx.Game.Time - _decoratedAt is >= 0 and var ago && ago < (_ctx.Game.Time - _enteredAt < 3 ? 0.1 : 1)))
            {
                // read once a second, more often at first, as the game puts them up a moment after the town
                (_decoratedAt, (var bulbs, var chests, var gold)) = (_ctx.Game.Time, _game.Decorations(_ctx.Memory));
                (_sky.Bulbs, _sky.Gold) = (bulbs, gold);
                if (_decorated != (bulbs.Count, chests)) _ctx.Log.Info($"Christmas in Mac Anu: {bulbs.Count} lights, {chests} chests{(gold == null ? "" : ", one of them golden")}");
                _decorated = (bulbs.Count, chests);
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

    private static double Now => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;

    public void Draw()
    {
        if (_clockBroken) return;
        try { _clock.Draw(Now, _ctx.Game.Time, _config.ClockTime); }
        catch (Exception e) { StopClock(e); }
    }

    public void DrawSettings()
    {
        var on = _config.On;
        if (Ui.Checkbox("Weather in the root towns", ref on)) Change(0);
        var signs = _config.Signs;
        if (Ui.Checkbox("Constellations now and then (Carmina)", ref signs)) Change(1);
        var clock = _config.Clock;
        if (Ui.Checkbox("Digital clock under the map", ref clock)) Change(2);
        if (Ui.Button("Clock time: " + ClockTimeText)) Change(3);
        var flash = !_config.NoFlash;
        if (Ui.Checkbox("Screen flash in areas with thunder", ref flash)) Change(4);
        if (_thunder.Wrong != null) Ui.TextWrapped($"The flash could not be turned off: {_thunder.Wrong}.");
        if (Ui.Button("Back to default")) Change(5);
        Ui.TextWrapped(_said != null && !_game.Works ? $"Not working: {_said}. The game is unchanged."
            : _said == null ? "Waiting for the game..."
            : _toneSaid != null && !_tone.Works ? $"Only Carmina Gadelica has weather: day and night could not be added ({_toneSaid})."
            : "Only you see it, and everyone with the addon has the same weather at the same time.");
    }
}
