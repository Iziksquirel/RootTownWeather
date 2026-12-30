// Checks the clock and the weather over a long time, and that what is drawn always fits. No game needed.
using System.Numerics;
using RootTownWeather;

int bad = 0, n = 0;
void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }

const double start = 1.8e9;
Town[] towns = [.. Towns.All, Towns.MacAnuAtChristmas];

// day and night go around without a jump, and so does the weather of every town
foreach (var town in towns)
{
    var (jumps, wrong) = (0, 0);
    for (var time = start; time < start + 20 * 86400; time += 7)
    {
        var (a, b) = (Air.At(town, time, null, 0), Air.At(town, time + 0.5, null, 0));
        if (Math.Abs(a.Hour.Night - b.Hour.Night) > 0.01f) jumps++;
        foreach (var look in Enum.GetValues<Look>()) if (Math.Abs(a.Much(look) - b.Much(look)) > 0.02f) jumps++;
        if (!town.Can(a.Now)) wrong++;
    }
    Check($"{town.Name}: no jumps", jumps == 0);
    Check($"{town.Name}: only its own weather", wrong == 0);
}

// Dun Loireag and Fort Ouph, right above it, have the same rain, storms and snow; a storm begins and ends in rain
{
    var (apart, dry, last) = (0, 0, Look.Clear);
    for (var time = start; time < start + 100 * 86400; time += 20)
    {
        var (below, above) = (Weather.At(Towns.DunLoireag, time).Now, Weather.At(Towns.FortOuph, time).Now);
        foreach (var look in new[] { Look.Rain, Look.Storm, Look.Snow, Look.Wind }) if (below == look != (above == look)) apart++;
        if (below == Look.Storm && last is not (Look.Storm or Look.Rain) || last == Look.Storm && below is not (Look.Storm or Look.Rain)) dry++;
        last = below;
    }
    Check("the two towns have the same weather", apart == 0);
    Check("storms come out of rain and end in rain", dry == 0);
}

// whatever the weather, the hour and the way the camera looks: numbers that make sense, and not more than the game takes
foreach (var town in towns)
{
    var (sky, most, nonsense) = (new Sky(), 0, 0);
    foreach (var look in Enum.GetValues<Look>().Where(town.Can))
        for (var hour = 1; hour <= (town.Cycle ? 4 : 1); hour++)
            for (var i = 0; i < 24; i++)
            {
                var (turn, tilt) = (i * MathF.Tau / 24, i % 5 * 0.2f - 0.3f);
                Vector3 ahead = new(MathF.Sin(turn) * MathF.Cos(tilt), MathF.Cos(turn) * MathF.Cos(tilt), MathF.Sin(tilt)), right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitZ));
                var camera = new Camera { Eye = new(300, -200, 250), Ahead = ahead, Right = right, Up = Vector3.Cross(right, ahead), Wide = 0.7f, High = 0.5f };
                var time = start + 977.7 * i;
                sky.Draw(town, camera, time, Air.At(town, time, look, hour), true);
                most = Math.Max(most, sky.Corners.Count);
                foreach (var c in sky.Corners) if (!float.IsFinite(c.X + c.Y + c.Z)) nonsense++;
            }
    Check($"{town.Name}: at most {most} corners", most <= 24570);
    Check($"{town.Name}: {nonsense} corners that make no sense", nonsense == 0);
}

// turning the camera a little takes no cloud out of the picture, and the big clouds stay behind the islands of Fort Ouph
foreach (var (town, look) in new[] { (Towns.FortOuph, Look.Wind), (Towns.FortOuph, Look.Snow), (Towns.DunLoireag, Look.Sunbeams) })
{
    var (sky, gone, near) = (new Sky(), 0, 0);
    for (var i = 0; i < 400; i++)
    {
        Vector3 eye = new(6000 * MathF.Sin(i * 1.7f), 6000 * MathF.Cos(i * 2.3f), 330);
        var time = start + 977.7 * i;
        Camera Turned(float turn)
        {
            Vector3 ahead = Vector3.Normalize(new(MathF.Sin(turn), MathF.Cos(turn), 0.1f - i % 4 * 0.1f)), right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitZ));
            return new() { Eye = eye, Ahead = ahead, Right = right, Up = Vector3.Cross(right, ahead), Wide = 0.9f, High = 0.5f };
        }
        HashSet<Corner> Drawn(Camera camera, Camera seen)
        {
            sky.Draw(town, camera, time, Air.At(town, time, look, 1), true);
            return sky.Corners.Where(c =>
            {
                var way = new Vector3(c.X, c.Y, c.Z) - eye;
                var far = Vector3.Dot(way, seen.Ahead);
                return c.Colour >> 24 > 0 && far > 0 && MathF.Abs(Vector3.Dot(way, seen.Right)) < far * seen.Wide && MathF.Abs(Vector3.Dot(way, seen.Up)) < far * seen.High;
            }).ToHashSet();
        }
        var camera = Turned(i * 0.37f);
        var all = Drawn(camera, camera);
        if (!all.SetEquals(Drawn(Turned(i * 0.37f + 0.10f), camera)) || !all.SetEquals(Drawn(Turned(i * 0.37f - 0.10f), camera))) gone++;
        if (town == Towns.FortOuph) near += all.Count(c => c.Z > town.CloudSea + 100 && new Vector2(c.X, c.Y).Length() < 21250);
    }
    Check($"{town.Name}, {look}: no cloud vanishes when the camera turns ({gone})", gone == 0);
    Check($"{town.Name}, {look}: no cloud among the islands ({near})", near == 0);
}

Console.WriteLine($"{n - bad} of {n} checks passed");
return bad;
