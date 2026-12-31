using System.IO.Compression;
using System.Numerics;
using System.Text;

namespace RootTownWeather;

/// <summary>The game's own Mad Grass, for the weather of Net Slum. The town doesn't have it loaded, so it is read from the player's own disc image, which the game needs anyway. Nothing of it is in the addon.</summary>
public sealed class Grass
{
    private const long Sector = 341529;                                   // epg1 on the only disc there is
    private const string Name = "epg1";
    /// <summary>About the middle of it, in the model's own measure: it stands 195 high.</summary>
    public static readonly Vector3 Middle = new(0, 95, 10);

    /// <summary>Null until it has been read, and if it can't be.</summary>
    public static Grass? Model { get; private set; }
    /// <summary>What came of it, for the log.</summary>
    public static string? Said { get; private set; }
    private static int _asked;

    public readonly Vector3[] Colours;
    public readonly ushort[] Faces;
    private readonly Vector3[][] _poses;
    private readonly Vector3[] _now, _before;

    /// <summary>Reads it on the side, once.</summary>
    public static void Ask(string? folder)
    {
        if (Interlocked.Exchange(ref _asked, 1) != 0) return;
        Task.Run(() =>
        {
            try
            {
                var disc = Find(folder) ?? throw new FileNotFoundException("no disc image next to the game");
                using var file = new FileStream(disc, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                file.Position = Sector * 2048;
                Load(file);
                Said = "read from the disc";
            }
            catch (Exception e) { Said = "not there: " + e.Message; }
        });
    }

    /// <summary>The game stands in Data, its disc image in the folder Iso next to that.</summary>
    private static string? Find(string? folder)
    {
        for (var at = folder == null ? null : new DirectoryInfo(folder); at != null; at = at.Parent)
            if (Path.Combine(at.FullName, "Iso") is var iso && Directory.Exists(iso) && Directory.GetFiles(iso, "*.iso") is { Length: > 0 } found) return found[0];
        return null;
    }

    public static void Load(Stream packed)
    {
        using var open = new GZipStream(packed, CompressionMode.Decompress, true);
        var all = new MemoryStream();
        var part = new byte[65536];
        for (int n; all.Length < 1 << 20 && (n = open.Read(part)) > 0;) all.Write(part, 0, n);
        Model = new Grass(all.ToArray());
    }

    private Grass(byte[] d)
    {
        int I(int p) => BitConverter.ToInt32(d, p);
        short S(int p) => BitConverter.ToInt16(d, p);
        if (d.Length < 0x100 || Encoding.ASCII.GetString(d, 0xC, 8).Split('\0')[0] != Name) throw new InvalidDataException("another file is in its place");
        var (files, names) = (I(0x44), I(0x48));
        var q = 0x4C + files * 32;
        string N(int i) => Encoding.ASCII.GetString(d, q + i * 32, 30).Split('\0')[0];
        var parts = new Dictionary<string, int>();
        for (var p = q + names * 32; p + 12 <= d.Length;)
        {
            var kind = (uint)I(p);
            if (kind >> 16 != 0xCCCC) { p += 4; continue; }
            var id = I(p + 8);
            if (kind is 0xCCCC0800 or 0xCCCC0400 or 0xCCCC0300 && id >= 0 && id < names) parts.TryAdd(N(id), p + 8);
            p += kind is 0xCCCC0800 or 0xCCCC0400 or 0xCCCC0300 ? 8 + I(p + 4) * 4 : 4;
        }
        Vector3[] Corners(string model)
        {
            var m = parts[model];
            var (size, many) = (BitConverter.ToSingle(d, m + 4) / 4096, I(m + 28));
            var at = new Vector3[many];
            for (var k = 0; k < many; k++) at[k] = new Vector3(S(m + 32 + 6 * k), S(m + 34 + 6 * k), S(m + 36 + 6 * k)) * size;
            return at;
        }
        // as it stands, then the shapes that its movements are mixed from: 2, 3 and 4 sway, 5 opens its mouth, 6 stretches, 9 and 10 bend to the side
        _poses = [.. new[] { 1, 2, 3, 4, 5, 6, 10 }.Select(k => Corners("MDL_epg1body" + k))];
        var n = _poses[0].Length;
        (_now, _before) = (new Vector3[n], new Vector3[n]);
        if (_poses.Any(p => p.Length != n) || n > 5000) throw new InvalidDataException("its shapes don't fit together");
        // the first has the rest too: which corners make a face (a strip), and the place of each in the picture
        var body = parts["MDL_epg1body1"] + 32;
        var turns = (body + n * 6 + 3) & ~3;
        var uv = turns + n * 8;
        // the picture: 256 x 128, one byte each, its colours in a table of their own
        var (tex, table) = (parts["TEX_epg1body"], parts["CLT_epg1body"] + 20);
        var (wide, high) = (1 << d[tex + 16], 1 << d[tex + 17]);
        Colours = new Vector3[n];
        for (var k = 0; k < n; k++)
        {
            var (x, y) = ((int)MathF.Floor(S(uv + 4 * k) / 256f * wide), (int)MathF.Floor(S(uv + 4 * k + 2) / 256f * high));
            var sum = Vector3.Zero;
            for (var a = -1; a <= 1; a++) for (var b = -1; b <= 1; b++) { var c = table + 4 * d[tex + 28 + ((y + b) & high - 1) * wide + ((x + a) & wide - 1)]; sum += new Vector3(d[c], d[c + 1], d[c + 2]); }
            Colours[k] = sum / (9 * 255);
        }
        // each face with its outside towards the side that its corners' own directions point to
        var faces = new List<ushort>();
        Vector3 Way(int k) => new((sbyte)d[turns + 4 * k], (sbyte)d[turns + 4 * k + 1], (sbyte)d[turns + 4 * k + 2]);
        for (var k = 2; k < n; k++)
        {
            if (d[turns + 4 * k + 3] != 0) continue;
            var (a, b, c) = (_poses[0][k - 2], _poses[0][k - 1], _poses[0][k]);
            var out_ = Vector3.Dot(Vector3.Cross(b - a, c - a), Way(k - 2) + Way(k - 1) + Way(k)) >= 0;
            faces.AddRange(out_ ? [(ushort)(k - 2), (ushort)(k - 1), (ushort)k] : [(ushort)(k - 1), (ushort)(k - 2), (ushort)k]);
        }
        Faces = [.. faces];
    }

    /// <summary>Its corners at a moment: it sways, stretches, bends a little, and now and then snaps at something. The array is used again.</summary>
    public Vector3[] Pose(Slum.Floating f, double since, bool before = false)
    {
        var t = (float)since * (f.Size < 2 ? 2.1f : 1) + f.Kind * 2.7f;
        float Wave(float speed, float off) => 0.5f + 0.5f * MathF.Sin(t * speed + off);
        var snap = MathF.Max(0, MathF.Sin(t * 5.2f)) * MathF.Max(0, 1 - MathF.Abs(t % 9.5f - 1.2f) / 1.2f);
        ReadOnlySpan<float> much = [0, 0.45f * Wave(0.9f, 1), 0.55f * Wave(1.35f, 0), 0.55f * Wave(1.35f, MathF.PI), 0.95f * snap, 0.55f * Wave(0.55f, 2), 0.45f * Wave(0.7f, 4)];
        var to = before ? _before : _now;
        for (var k = 0; k < to.Length; k++)
        {
            var at = _poses[0][k];
            for (var p = 1; p < _poses.Length; p++) at += (_poses[p][k] - _poses[0][k]) * much[p];
            to[k] = at;
        }
        return to;
    }
}
